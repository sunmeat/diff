using System.Collections.Immutable;
using System.Globalization;

namespace Sunmeat.Diff;

/// <summary>An optional exclusion for object comparison and a guard against serialization in object patches.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = true)]
public sealed class DiffIgnoreAttribute : Attribute;

/// <summary>A custom comparison for a specific runtime type.</summary>
public interface IDiffComparer
{
    /// <summary>Returns the comparison result, or null to continue with the standard comparison.</summary>
    bool? TryCompare(object first, object second, DiffPath path);
}

/// <summary>Comparison policy. Options are snapshotted at the start of every comparison.</summary>
public sealed record DiffOptions
{
    /// <summary>Uses ordinal case-insensitive text comparison.</summary>
    public bool IgnoreCase { get; init; }
    /// <summary>Ignores Unicode whitespace in strings.</summary>
    public bool IgnoreWhitespace { get; init; }
    /// <summary>Compares sequences as multisets.</summary>
    public bool IgnoreCollectionOrder { get; init; }
    /// <summary>Compares dictionaries' string keys without considering case.</summary>
    public bool IgnoreDictionaryKeyCase { get; init; }
    /// <summary>Reports a separate change when runtime types differ.</summary>
    public bool CompareRuntimeTypes { get; init; } = true;
    /// <summary>Compares the topology of paired reference objects and reports alias changes.</summary>
    public bool CompareReferenceTopology { get; init; }
    /// <summary>Stops as soon as a change has been recorded.</summary>
    public bool StopAfterFirstDifference { get; init; }
    /// <summary>Absolute numeric tolerance. Zero uses exact numeric equality.</summary>
    public double AbsoluteNumericTolerance { get; init; }
    /// <summary>Relative tolerance scaled by the larger absolute operand.</summary>
    public double RelativeNumericTolerance { get; init; }
    /// <summary>Tolerance for DateTime, DateTimeOffset, DateOnly, TimeOnly and TimeSpan.</summary>
    public TimeSpan DateTimeTolerance { get; init; }
    /// <summary>Maximum nesting level, counting the root as level zero.</summary>
    public int MaxDepth { get; init; } = 64;
    /// <summary>Maximum number of changes returned.</summary>
    public int MaxChanges { get; init; } = 2_000;
    /// <summary>Maximum number of entries enumerated per collection or matching group.</summary>
    public int MaxCollectionSize { get; init; } = 100_000;
    /// <summary>Maximum visits, including comparisons used to match unordered items.</summary>
    public int MaxNodes { get; init; } = 1_000_000;
    /// <summary>Maximum characters for text and document inputs. The same numeric cap applies to buffered file bytes.</summary>
    public int MaxInputSize { get; init; } = 4 * 1024 * 1024;
    /// <summary>Maximum displayed characters per value.</summary>
    public int MaxValueLength { get; init; } = 512;
    /// <summary>Maximum combined path and value characters retained by a comparison result.</summary>
    public int MaxReportCharacters { get; init; } = 4 * 1024 * 1024;
    /// <summary>Member names ignored at any depth using ordinal matching.</summary>
    public ImmutableArray<string> IgnoredMembers { get; init; } = [];
    /// <summary>Optional inclusion policy for object members. The callback receives the typed path.</summary>
    public Func<DiffPath, bool>? IncludeMember { get; init; }
    /// <summary>Exact display paths to exclude using ordinal matching.</summary>
    public ImmutableArray<string> IgnoredPaths { get; init; } = [];
    /// <summary>Additional names to mask with ordinal case-insensitive matching.</summary>
    public ImmutableArray<string> RedactedMembers { get; init; } = [];
    /// <summary>Additional redaction predicate for typed paths.</summary>
    public Func<DiffPath, bool>? RedactPath { get; init; }
    /// <summary>Report culture. Null follows CurrentUICulture. Unknown languages fall back to English.</summary>
    public CultureInfo? Culture { get; init; }
    /// <summary>Custom comparers evaluated in registration order.</summary>
    public ImmutableArray<IDiffComparer> Comparers { get; init; } = [];

    /// <summary>Returns options that also redact the supplied member or string key.</summary>
    public DiffOptions Redact(string member) => this with { RedactedMembers = RedactedMembers.Add(member) };

    internal DiffOptions Validated()
    {
        if (MaxDepth is < 1 or > 256 || MaxChanges is < 1 or > 100_000 || MaxCollectionSize is < 1 or > 1_000_000 ||
            MaxNodes is < 1 or > 10_000_000 || MaxInputSize is < 1 or > 128 * 1024 * 1024 ||
            MaxReportCharacters is < 64 or > 128 * 1024 * 1024 || MaxValueLength is < 16 or > 8_192 || DateTimeTolerance < TimeSpan.Zero ||
            !double.IsFinite(AbsoluteNumericTolerance) || AbsoluteNumericTolerance < 0 ||
            !double.IsFinite(RelativeNumericTolerance) || RelativeNumericTolerance < 0 ||
            IgnoredMembers.IsDefault || IgnoredPaths.IsDefault || RedactedMembers.IsDefault || Comparers.IsDefault ||
            Comparers.Any(comparer => comparer is null))
            throw new ArgumentException("Invalid comparison limits or options.");
        return this;
    }
}
