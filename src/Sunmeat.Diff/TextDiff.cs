using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Sunmeat.Diff;

/// <summary>Token boundaries used when comparing text.</summary>
public enum TextDiffMode
{
    /// <summary>Whole lines with their line endings.</summary>
    Line,
    /// <summary>Words, intervening whitespace and punctuation.</summary>
    Word,
    /// <summary>Individual Unicode scalar values.</summary>
    Rune,
    /// <summary>User-perceived text elements, including combined characters and emoji.</summary>
    Grapheme
}

/// <summary>Settings for tokenization, matching and unified display.</summary>
public sealed record TextDiffOptions
{
    /// <summary>Shared comparison and input limits.</summary>
    public DiffOptions? Comparison { get; init; }
    /// <summary>Token granularity.</summary>
    public TextDiffMode Mode { get; init; } = TextDiffMode.Line;
    /// <summary>Allows CRLF and LF to match. A missing final newline is distinguished.</summary>
    public bool IgnoreLineEndings { get; init; }
    /// <summary>Omits empty and whitespace-only lines in line mode.</summary>
    public bool IgnoreEmptyLines { get; init; }
    /// <summary>Optional Unicode normalization applied to the matching keys.</summary>
    public NormalizationForm? Normalize { get; init; }
    /// <summary>Size of unchanged context around unified hunks.</summary>
    public int ContextLines { get; init; } = 3;
    /// <summary>Maximum number of cells in the exact LCS computation.</summary>
    public int MaxMatrixCells { get; init; } = 2_000_000;
}

internal enum EditKind { Same, Remove, Add }
internal readonly record struct TextEdit(EditKind Kind, string Text);

/// <summary>The bounded edit sequence and its report. Exact line mode can produce a unified patch.</summary>
public sealed class TextDiffResult
{
    private readonly ImmutableArray<TextEdit> edits;
    private readonly TextDiffOptions options;

    internal TextDiffResult(DiffResult result, ImmutableArray<TextEdit> edits, TextDiffOptions options, bool minimal) =>
        (Summary, this.edits, this.options, IsMinimal) = (result, edits, options, minimal);

    /// <summary>Generic changes and report exports.</summary>
    public DiffResult Summary { get; }
    /// <summary>Whether the configured comparison completed without edits.</summary>
    public bool AreEqual => Summary.AreEqual;
    /// <summary>Whether any edits were reported.</summary>
    public bool HasChanges => Summary.HasChanges;
    /// <summary>Whether LCS calculated a minimal sequence under the configured matching policy.</summary>
    public bool IsMinimal { get; }

    /// <summary>Returns a display-oriented unified diff. Use exact line settings for interoperable patch data.</summary>
    public string ToUnifiedDiff(string oldName = "old", string newName = "new")
    {
        if (options.Mode != TextDiffMode.Line || Summary.IsIncomplete || options.Comparison?.RedactPath is not null)
            throw new InvalidOperationException("A unified diff requires a complete line comparison.");
        if (!HasChanges)
            return "";

        var output = new StringBuilder();
        // These labels are file identifiers within the unified format, rather than filesystem paths.
        output.Append("--- ").Append(DiffResult.SafeLine(oldName)).Append('\n')
            .Append("+++ ").Append(DiffResult.SafeLine(newName)).Append('\n');

        var starts = new int[edits.Length + 1];
        var ends = new int[edits.Length + 1];
        for (var i = 0; i < edits.Length; i++)
        {
            starts[i + 1] = starts[i] + (edits[i].Kind != EditKind.Add ? 1 : 0);
            ends[i + 1] = ends[i] + (edits[i].Kind != EditKind.Remove ? 1 : 0);
        }

        var position = 0;
        while (position < edits.Length)
        {
            while (position < edits.Length && edits[position].Kind == EditKind.Same)
                position++;
            if (position == edits.Length)
                break;
            var from = Math.Max(0, position - options.ContextLines);
            var lastChange = position++;
            while (position < edits.Length && position - lastChange <= 2 * options.ContextLines + 1)
            {
                if (edits[position].Kind != EditKind.Same)
                    lastChange = position;
                position++;
            }
            var until = Math.Min(edits.Length, lastChange + options.ContextLines + 1);
            var oldCount = starts[until] - starts[from];
            var newCount = ends[until] - ends[from];
            output.Append("@@ -").Append(Range(starts[from], oldCount)).Append(" +")
                .Append(Range(ends[from], newCount)).Append(" @@\n");
            for (var i = from; i < until; i++)
            {
                var edit = edits[i];
                output.Append(edit.Kind == EditKind.Add ? '+' : edit.Kind == EditKind.Remove ? '-' : ' ');
                output.Append(edit.Text);
                if (!edit.Text.EndsWith('\n'))
                {
                    output.Append('\n');
                    if (!edit.Text.EndsWith('\r'))
                        output.Append("\\ No newline at end of file\n");
                }
            }
            position = until;
        }
        return output.ToString();

        static string Range(int previous, int count) =>
            (count == 0 ? previous : previous + 1).ToString(CultureInfo.InvariantCulture) + "," + count.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Returns a plain-text display of additions and removals.</summary>
    public string ToInlineDiff() => Summary.ToText();

    /// <summary>Returns the standalone report with old and new values displayed side by side.</summary>
    public string ToHtml() => Summary.ToHtml();
}

/// <summary>Text comparison entry points.</summary>
public static partial class Diff
{
    /// <summary>Compares text with the supplied granularity and default matching options.</summary>
    public static TextDiffResult CompareText(string first, string second, TextDiffMode mode) =>
        CompareText(first, second, new TextDiffOptions { Mode = mode });

    /// <summary>Compares text using bounded LCS and a prefix/suffix fallback for large edit regions.</summary>
    public static TextDiffResult CompareText(string first, string second, TextDiffOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        options ??= new TextDiffOptions();
        if (!Enum.IsDefined(options.Mode) || options.ContextLines is < 0 or > 100 ||
            options.MaxMatrixCells is < 1 or > 10_000_000 ||
            options.Normalize is { } form && !Enum.IsDefined(form) ||
            options.IgnoreEmptyLines && options.Mode != TextDiffMode.Line)
            throw new ArgumentException("Invalid text comparison settings.");

        var settings = Settings(options.Comparison);
        var changes = new ChangeBuffer(settings);
        var edits = ImmutableArray.CreateBuilder<TextEdit>();
        if (first.Length > settings.MaxInputSize || second.Length > settings.MaxInputSize)
        {
            changes.FinishEarly(DiffLimit.InputSize);
            return new TextDiffResult(changes.ToResult(), [], options, minimal: false);
        }

        var a = TextTokens.Read(first, options, settings, changes);
        var b = changes.Stopped ? [] : TextTokens.Read(second, options, settings, changes);
        if (changes.Stopped)
            return new TextDiffResult(changes.ToResult(), [], options, minimal: false);

        var comparer = settings.IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var prefix = 0;
        while (prefix < a.Count && prefix < b.Count && comparer.Equals(a[prefix].Key, b[prefix].Key))
            prefix++;
        var suffix = 0;
        while (suffix < a.Count - prefix && suffix < b.Count - prefix &&
            comparer.Equals(a[a.Count - suffix - 1].Key, b[b.Count - suffix - 1].Key))
            suffix++;

        for (var i = 0; i < prefix; i++)
            edits.Add(new TextEdit(EditKind.Same, a[i].Original));
        var oldCount = a.Count - prefix - suffix;
        var newCount = b.Count - prefix - suffix;
        var cells = ((long)oldCount + 1) * (newCount + 1);
        var minimal = oldCount == 0 || newCount == 0 || cells <= options.MaxMatrixCells;

        if (!minimal || oldCount == 0 || newCount == 0)
        {
            for (var i = 0; i < oldCount && !changes.Stopped; i++)
                Change(EditKind.Remove, a[prefix + i].Original, prefix + i);
            for (var i = 0; i < newCount && !changes.Stopped; i++)
                Change(EditKind.Add, b[prefix + i].Original, prefix + i);
        }
        else
        {
            var width = newCount + 1;
            var lcs = new int[(int)cells];
            for (var i = oldCount - 1; i >= 0; i--)
            {
                for (var j = newCount - 1; j >= 0; j--)
                {
                    lcs[i * width + j] = comparer.Equals(a[prefix + i].Key, b[prefix + j].Key)
                        ? 1 + lcs[(i + 1) * width + j + 1]
                        : Math.Max(lcs[(i + 1) * width + j], lcs[i * width + j + 1]);
                }
            }

            int oldIndex = 0, newIndex = 0;
            while ((oldIndex < oldCount || newIndex < newCount) && !changes.Stopped)
            {
                if (oldIndex < oldCount && newIndex < newCount &&
                    comparer.Equals(a[prefix + oldIndex].Key, b[prefix + newIndex].Key))
                {
                    edits.Add(new TextEdit(EditKind.Same, a[prefix + oldIndex].Original));
                    oldIndex++;
                    newIndex++;
                }
                else if (newIndex < newCount && (oldIndex == oldCount ||
                    lcs[oldIndex * width + newIndex + 1] > lcs[(oldIndex + 1) * width + newIndex]))
                {
                    Change(EditKind.Add, b[prefix + newIndex].Original, prefix + newIndex);
                    newIndex++;
                }
                else
                {
                    Change(EditKind.Remove, a[prefix + oldIndex].Original, prefix + oldIndex);
                    oldIndex++;
                }
            }
        }

        if (!changes.Stopped)
            for (var i = a.Count - suffix; i < a.Count; i++)
                edits.Add(new TextEdit(EditKind.Same, a[i].Original));
        return new TextDiffResult(changes.ToResult(), edits.ToImmutable(), options, minimal && !changes.Stopped);

        void Change(EditKind kind, string raw, int index)
        {
            var path = DiffPath.Root.Index(index);
            var shown = Comparison.IsRedacted(path, settings) ? DiffValue.Redacted : DiffValue.Display(changes.Bound(raw));
            edits.Add(new TextEdit(kind, raw));
            changes.Add(kind == EditKind.Add
                ? new DiffChange(path, DiffChangeKind.Added, DiffValue.Missing, shown)
                : new DiffChange(path, DiffChangeKind.Removed, shown, DiffValue.Missing));
        }
    }
}

internal static class TextTokens
{
    internal readonly record struct Token(string Original, string Key);

    public static List<Token> Read(string text, TextDiffOptions options, DiffOptions settings, ChangeBuffer changes)
    {
        var results = new List<Token>();
        foreach (var raw in Iterate(text, options.Mode))
        {
            if (options.IgnoreEmptyLines && string.IsNullOrWhiteSpace(raw))
                continue;
            if (results.Count == settings.MaxCollectionSize)
            {
                changes.FinishEarly(DiffLimit.Collection);
                break;
            }
            var key = raw;
            if (options.IgnoreLineEndings)
                key = key.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
            if (settings.IgnoreWhitespace)
                key = string.Concat(key.Where(character => !char.IsWhiteSpace(character) ||
                    options.Mode == TextDiffMode.Line && character is '\n' or '\r'));
            if (options.Normalize is { } form)
                key = key.Normalize(form);
            results.Add(new Token(raw, key));
        }
        return results;
    }

    private static IEnumerable<string> Iterate(string text, TextDiffMode mode)
    {
        if (mode == TextDiffMode.Grapheme)
        {
            var elements = StringInfo.GetTextElementEnumerator(text);
            while (elements.MoveNext())
                yield return elements.GetTextElement();
        }
        else if (mode == TextDiffMode.Rune)
        {
            var index = 0;
            foreach (var rune in text.EnumerateRunes())
            {
                yield return text.Substring(index, rune.Utf16SequenceLength);
                index += rune.Utf16SequenceLength;
            }
        }
        else if (mode == TextDiffMode.Line)
        {
            var start = 0;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] is not ('\r' or '\n'))
                    continue;
                if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    i++;
                yield return text[start..(i + 1)];
                start = i + 1;
            }
            if (start < text.Length)
                yield return text[start..];
        }
        else
        {
            var start = 0;
            var index = 0;
            var previous = -1;
            foreach (var rune in text.EnumerateRunes())
            {
                var group = Rune.IsWhiteSpace(rune) ? 1 : Rune.IsLetterOrDigit(rune) ||
                    Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark ? 2 : 3;
                if (index != start && (group != previous || group == 3))
                {
                    yield return text[start..index];
                    start = index;
                }
                previous = group;
                index += rune.Utf16SequenceLength;
            }
            if (start < text.Length)
                yield return text[start..];
        }
    }
}
