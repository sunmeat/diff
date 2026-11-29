using System.Collections.Immutable;
using System.Globalization;

namespace Sunmeat.Diff;

/// <summary>A category of detected change.</summary>
public enum DiffChangeKind
{
    /// <summary>A new value exists.</summary>
    Added,
    /// <summary>A previous value is absent.</summary>
    Removed,
    /// <summary>Values differ.</summary>
    Modified,
    /// <summary>An identified value changed position or parent.</summary>
    Moved,
    /// <summary>A directory comparison found a candidate rename.</summary>
    Renamed,
    /// <summary>The values have different types.</summary>
    TypeChanged,
    /// <summary>A paired reference aliases a different object.</summary>
    ReferenceChanged,
    /// <summary>File metadata changed.</summary>
    MetadataChanged
}

/// <summary>A bounded, immutable display snapshot. Missing values, nulls, and redacted values are distinct.</summary>
public sealed record DiffValue(bool IsPresent, bool IsNull, bool IsRedacted, string? Text)
{
    internal static DiffValue Missing { get; } = new(false, false, false, null);
    internal static DiffValue Null { get; } = new(true, true, false, null);
    internal static DiffValue Redacted { get; } = new(true, false, true, null);
    internal static DiffValue Display(string text) => new(true, false, false, text);
}

/// <summary>A difference with structured paths and independent display snapshots.</summary>
public sealed record DiffChange(DiffPath Path, DiffChangeKind Kind, DiffValue OldValue, DiffValue NewValue,
    DiffPath? OldPath = null, DiffPath? NewPath = null)
{
    /// <summary>Number of bytes spanned by a binary change, when applicable.</summary>
    public long? ByteCount { get; init; }
}

/// <summary>Explains why a comparison did not inspect every value.</summary>
public enum DiffLimit
{
    /// <summary>A comparison inspected its entire configured scope.</summary>
    None,
    /// <summary>The maximum nesting level was reached.</summary>
    Depth,
    /// <summary>The maximum number of entries in a collection was reached.</summary>
    Collection,
    /// <summary>The configured visit budget was reached.</summary>
    Work,
    /// <summary>The maximum number of reported changes was reached.</summary>
    Changes,
    /// <summary>The caller requested termination after the first change.</summary>
    FirstDifference,
    /// <summary>The input exceeded a configured size.</summary>
    InputSize,
    /// <summary>The retained paths and previews reached the report budget.</summary>
    ReportSize
}

/// <summary>The result of a bounded comparison with immutable, sanitized display values.</summary>
public sealed partial class DiffResult
{
    internal DiffResult(ImmutableArray<DiffChange> changes, DiffLimit limit, CultureInfo culture)
    {
        Changes = changes;
        Limit = limit;
        Culture = CultureInfo.ReadOnly((CultureInfo)culture.Clone());
    }

    /// <summary>Reported changes in deterministic order.</summary>
    public ImmutableArray<DiffChange> Changes { get; }
    /// <summary>Termination reason, or None when the comparison completed.</summary>
    public DiffLimit Limit { get; }
    /// <summary>True when further changes may exist.</summary>
    public bool IsIncomplete => Limit != DiffLimit.None;
    /// <summary>True only when the entire comparison completed without a change.</summary>
    public bool AreEqual => Changes.IsEmpty && !IsIncomplete;
    /// <summary>Whether a difference was found.</summary>
    public bool HasChanges => !Changes.IsEmpty;
    /// <summary>Number of reported changes.</summary>
    public int ChangeCount => Changes.Length;
    /// <summary>Number of additions.</summary>
    public int AddedCount => Count(DiffChangeKind.Added);
    /// <summary>Number of removals.</summary>
    public int RemovedCount => Count(DiffChangeKind.Removed);
    /// <summary>Number of modified values, excluding type and reference changes.</summary>
    public int ModifiedCount => Count(DiffChangeKind.Modified);
    /// <summary>Number of moves.</summary>
    public int MovedCount => Count(DiffChangeKind.Moved);
    /// <summary>Number of detected candidate renames.</summary>
    public int RenamedCount => Count(DiffChangeKind.Renamed);
    /// <summary>Culture for human-readable report labels.</summary>
    public CultureInfo Culture { get; }

    /// <summary>Counts a particular change category.</summary>
    public int Count(DiffChangeKind kind) => Changes.Count(change => change.Kind == kind);

    /// <inheritdoc />
    public override string ToString() => ToText();

    internal static string SafeLine(string value) => string.Concat(value.Select(character =>
        char.IsControl(character) || character is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069' ? ' ' : character));
}

internal sealed class ChangeBuffer(DiffOptions options)
{
    private readonly ImmutableArray<DiffChange>.Builder events = ImmutableArray.CreateBuilder<DiffChange>();
    private int visits;
    private long reportCharacters;
    public DiffLimit Limit { get; private set; }
    public bool Stopped => Limit != DiffLimit.None;
    public bool HasChanges => events.Count > 0;

    public void FinishEarly(DiffLimit reason)
    {
        if (!Stopped)
            Limit = reason;
    }

    public bool Visit(int depth)
    {
        if (Stopped)
            return false;
        if (depth > options.MaxDepth)
            FinishEarly(DiffLimit.Depth);
        else if (++visits > options.MaxNodes)
            FinishEarly(DiffLimit.Work);
        return !Stopped;
    }

    public void Add(DiffChange change)
    {
        if (Stopped)
            return;
        if (events.Count == options.MaxChanges)
            FinishEarly(DiffLimit.Changes);
        else
        {
            reportCharacters += 32L + Measure(change.Path) + Measure(change.OldPath) + Measure(change.NewPath) +
                (change.OldValue.Text?.Length ?? 0) + (change.NewValue.Text?.Length ?? 0);
            if (reportCharacters > options.MaxReportCharacters)
            {
                FinishEarly(DiffLimit.ReportSize);
                return;
            }
            events.Add(change);
            if (options.StopAfterFirstDifference)
                FinishEarly(DiffLimit.FirstDifference);
        }
    }

    private static long Measure(DiffPath? path) => path is null ? 0 :
        path.Segments.Sum(segment => 4L + segment.Value.Length + (segment.KeyType?.Length ?? 0));

    public DiffResult ToResult() => new(events.ToImmutable(), Limit, options.Culture ?? CultureInfo.CurrentUICulture);

    public string Bound(string text)
    {
        if (text.Length <= options.MaxValueLength)
            return text;
        var length = options.MaxValueLength - 1;
        if (char.IsHighSurrogate(text[length - 1]))
            length--;
        return text[..length] + "…";
    }
}
