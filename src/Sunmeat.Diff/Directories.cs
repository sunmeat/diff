using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Sunmeat.Diff;

/// <summary>Policy for walking and matching two directory trees.</summary>
public sealed record DirectoryDiffOptions
{
    /// <summary>Shared resource and reporting settings.</summary>
    public DiffOptions? Comparison { get; init; }
    /// <summary>Includes nested directories.</summary>
    public bool Recursive { get; init; } = true;
    /// <summary>Uses exact bytes when comparing files with the same path, or length alone when false.</summary>
    public bool CompareFileContents { get; init; } = true;
    /// <summary>Matches unique exact-content candidates when paths differ.</summary>
    public bool DetectRenames { get; init; }
    /// <summary>Checks file last-write time. Directory timestamps are excluded.</summary>
    public bool CompareMetadata { get; init; }
    /// <summary>Compares paths ordinally without case. Ambiguous names are rejected.</summary>
    public bool IgnorePathCase { get; init; }
    /// <summary>Maximum numbers of byte comparisons for rename detection before reporting remaining paths separately.</summary>
    public int MaxRenameComparisons { get; init; } = 256;
    /// <summary>Relative glob exclusions. A lone name pattern matches any path segment.</summary>
    public ImmutableArray<string> Exclude { get; init; } = [];
}

public static partial class Diff
{
    /// <summary>Compares two directory trees without following reparse points or symbolic links.</summary>
    public static DiffResult CompareDirectories(string first, string second, DirectoryDiffOptions? options = null) =>
        DirectoryCoreAsync(first, second, options, false, null, default).GetAwaiter().GetResult();

    /// <summary>Compares two directory trees with cancellable streaming file reads.</summary>
    public static ValueTask<DiffResult> CompareDirectoriesAsync(string first, string second, DirectoryDiffOptions? options = null,
        CancellationToken cancellationToken = default, IProgress<DiffProgress>? progress = null) =>
        DirectoryCoreAsync(first, second, options, true, progress, cancellationToken);

    private static async ValueTask<DiffResult> DirectoryCoreAsync(string first, string second, DirectoryDiffOptions? options,
        bool async, IProgress<DiffProgress>? progress, CancellationToken token)
    {
        options ??= new DirectoryDiffOptions();
        if (options.MaxRenameComparisons is < 1 or > 10_000 || options.Exclude.IsDefault || options.Exclude.Length > 64)
            throw new ArgumentException("Invalid directory comparison options.");

        var settings = Settings(options.Comparison);
        var changes = new ChangeBuffer(settings);
        var comparer = options.IgnorePathCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var globs = options.Exclude.Select(pattern => Glob.Compile(pattern, options.IgnorePathCase)).ToArray();
        var left = Inventory(first);
        if (changes.Stopped)
            return changes.ToResult();
        var right = Inventory(second);
        if (changes.Stopped)
            return changes.ToResult();
        var names = left.Keys.Concat(right.Keys).Distinct(comparer).Order(StringComparer.Ordinal);
        var removals = new List<DirectoryEntry>();
        var additions = new List<DirectoryEntry>();
        var pairs = new List<(DirectoryEntry Old, DirectoryEntry New)>();
        var compared = 0;

        foreach (var name in names)
        {
            token.ThrowIfCancellationRequested();
            var path = PathFor(name);
            if (Comparison.Ignored(path, settings))
                continue;

            left.TryGetValue(name, out var a);
            right.TryGetValue(name, out var b);
            if (a is null)
                additions.Add(b!);
            else if (b is null)
                removals.Add(a);
            else
                pairs.Add((a, b));
        }

        foreach (var (before, after) in pairs)
        {
            if (changes.Stopped)
                break;
            var path = PathFor(before.Relative);
            if (before.Directory != after.Directory)
            {
                Add(DiffChangeKind.TypeChanged, before, after);
                continue;
            }
            if (before.Directory)
                continue;

            var equal = before.Length == after.Length &&
                (!options.CompareFileContents || await SameBytes(before, after).ConfigureAwait(false));
            if (!equal)
                Add(DiffChangeKind.Modified, before, after);
            if (!changes.Stopped && options.CompareMetadata && before.LastWrite != after.LastWrite)
            {
                var redact = Comparison.IsRedacted(path, settings);
                changes.Add(new DiffChange(path, DiffChangeKind.MetadataChanged,
                    Metadata(before, redact), Metadata(after, redact)));
            }
        }
        if (!changes.Stopped && options.DetectRenames)
            await MatchRenames().ConfigureAwait(false);
        foreach (var before in removals)
            Add(DiffChangeKind.Removed, before, null);
        foreach (var after in additions)
            Add(DiffChangeKind.Added, null, after);

        return changes.ToResult();

        Dictionary<string, DirectoryEntry> Inventory(string path)
        {
            ArgumentException.ThrowIfNullOrEmpty(path);
            token.ThrowIfCancellationRequested();
            var root = Path.GetFullPath(path);
            var attributes = File.GetAttributes(root);
            if ((attributes & FileAttributes.Directory) == 0 || attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Comparison requires a directory root without a reparse point.");

            var result = new Dictionary<string, DirectoryEntry>(comparer);
            var pending = new Stack<(string Full, string Relative, int Depth)>();
            pending.Push((root, "", 0));
            while (pending.TryPop(out var folder) && !changes.Stopped)
            {
                if (!changes.Visit(folder.Depth))
                    break;
                if ((File.GetAttributes(folder.Full) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("A directory changed into a reparse point during enumeration.");

                foreach (var entry in Directory.EnumerateFileSystemEntries(folder.Full))
                {
                    token.ThrowIfCancellationRequested();
                    if (!changes.Visit(folder.Depth + 1))
                        break;
                    var name = Path.GetFileName(entry);
                    var relative = folder.Relative.Length == 0 ? name : folder.Relative + "/" + name;
                    var info = new FileInfo(entry);
                    if (globs.Any(glob => glob.Excludes(relative, name)) ||
                        (info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
                        continue;
                    if (result.Count == settings.MaxCollectionSize)
                    {
                        changes.FinishEarly(DiffLimit.Collection);
                        break;
                    }
                    var isDirectory = info.Attributes.HasFlag(FileAttributes.Directory);
                    var item = new DirectoryEntry(relative, entry, isDirectory, isDirectory ? 0 : info.Length,
                        options.CompareMetadata ? info.LastWriteTimeUtc : default);
                    if (!result.TryAdd(relative, item))
                        throw new IOException("Directory paths are ambiguous under the selected case policy.");
                    if (isDirectory && options.Recursive)
                        pending.Push((entry, relative, folder.Depth + 1));
                }
            }
            return result;
        }

        async ValueTask<bool> SameBytes(DirectoryEntry a, DirectoryEntry b)
        {
            token.ThrowIfCancellationRequested();
            using var oldFile = Open(a.Full, async);
            using var newFile = Open(b.Full, async);
            var exact = Diff.Defaults with { StopAfterFirstDifference = true };
            var result = await CompareStreamsAsync(oldFile, newFile, exact, async, null, token).ConfigureAwait(false);
            progress?.Report(new DiffProgress(0, ++compared));
            return result.AreEqual;
        }

        async ValueTask MatchRenames()
        {
            var targets = additions.Where(item => !item.Directory).ToLookup(item => item.Length);
            var matches = new List<(DirectoryEntry Old, DirectoryEntry New)>();
            var attempts = 0;
            foreach (var before in removals.Where(item => !item.Directory))
            {
                foreach (var after in targets[before.Length])
                {
                    if (++attempts > options.MaxRenameComparisons)
                        return;
                    if (await SameBytes(before, after).ConfigureAwait(false))
                        matches.Add((before, after));
                }
            }

            var oldMatches = matches.ToLookup(match => match.Old.Relative, comparer);
            var newMatches = matches.ToLookup(match => match.New.Relative, comparer);
            foreach (var match in matches)
            {
                if (changes.Stopped)
                    break;
                if (oldMatches[match.Old.Relative].Count() != 1 || newMatches[match.New.Relative].Count() != 1)
                    continue;

                var oldParent = Parent(match.Old.Relative);
                var newParent = Parent(match.New.Relative);
                var kind = comparer.Equals(oldParent, newParent) ? DiffChangeKind.Renamed : DiffChangeKind.Moved;
                Add(kind, match.Old, match.New, PathFor(match.Old.Relative), PathFor(match.New.Relative));
                removals.Remove(match.Old);
                additions.Remove(match.New);
            }
        }

        void Add(DiffChangeKind kind, DirectoryEntry? a, DirectoryEntry? b, DiffPath? oldPath = null, DiffPath? newPath = null)
        {
            var path = PathFor((b ?? a)!.Relative);
            var redact = Comparison.IsRedacted(path, settings) || oldPath is not null && Comparison.IsRedacted(oldPath, settings);
            changes.Add(new DiffChange(path, kind, Describe(a, redact), Describe(b, redact), oldPath, newPath));
        }

        static DiffPath PathFor(string relative) => relative.Split('/').Aggregate(DiffPath.Root, (path, segment) => path.Member(segment));
        static string Parent(string relative) => relative.Contains('/') ? relative[..relative.LastIndexOf('/')] : "";
        static DiffValue Describe(DirectoryEntry? entry, bool masked) => entry is null ? DiffValue.Missing :
            masked ? DiffValue.Redacted : DiffValue.Display(entry.Directory ? "[Directory]" :
            entry.Length.ToString(CultureInfo.InvariantCulture) + " bytes");
        static DiffValue Metadata(DirectoryEntry entry, bool masked) => masked ? DiffValue.Redacted :
            DiffValue.Display(entry.LastWrite.ToString("O", CultureInfo.InvariantCulture));
    }

    private sealed record DirectoryEntry(string Relative, string Full, bool Directory, long Length, DateTime LastWrite);
}

internal sealed class Glob(Regex expression, bool bySegment)
{
    public bool Excludes(string path, string segment) => expression.IsMatch(bySegment ? segment : path);

    public static Glob Compile(string pattern, bool ignoreCase)
    {
        if (pattern is not { Length: > 0 and <= 256 } || pattern.Contains('\\'))
            throw new ArgumentException("A directory glob must be between one and 256 characters and use forward slashes.");
        var value = new StringBuilder("\\A");
        var folder = pattern.EndsWith("/**", StringComparison.Ordinal);
        var length = folder ? pattern.Length - 3 : pattern.Length;
        for (var i = 0; i < length; i++)
        {
            var symbol = pattern[i];
            if (symbol == '*' && i + 1 < length && pattern[i + 1] == '*')
            {
                i++;
                if (i + 1 < length && pattern[i + 1] == '/')
                {
                    i++;
                    value.Append("(?:.*/)?");
                }
                else
                    value.Append(".*");
            }
            else if (symbol == '*')
                value.Append("[^/]*");
            else if (symbol == '?')
                value.Append("[^/]");
            else
                value.Append(Regex.Escape(symbol.ToString()));
        }
        if (folder)
            value.Append("(?:/.*)?");
        value.Append("\\z");
        return new Glob(new Regex(value.ToString(), RegexOptions.NonBacktracking | RegexOptions.CultureInvariant |
            (ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None)), !pattern.Contains('/'));
    }
}
