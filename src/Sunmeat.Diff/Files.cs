using System.Buffers;
using System.Globalization;
using System.Text;

namespace Sunmeat.Diff;

/// <summary>File format selection.</summary>
public enum FileDiffMode
{
    /// <summary>Recognizes JSON and XML by extension and parse success, then tries text and binary.</summary>
    Auto,
    /// <summary>Compares decoded text line by line.</summary>
    Text,
    /// <summary>Requires matching .json or .xml extensions and compares the parsed structure.</summary>
    Structural,
    /// <summary>Compares bytes without decoding.</summary>
    Binary
}

/// <summary>Settings for file comparisons.</summary>
public sealed record FileDiffOptions
{
    /// <summary>File format policy.</summary>
    public FileDiffMode Mode { get; init; }
    /// <summary>Shared limits and report culture.</summary>
    public DiffOptions? Comparison { get; init; }
    /// <summary>Treats CRLF and LF as equal in text file comparisons by default.</summary>
    public bool IgnoreLineEndings { get; init; } = true;
}

/// <summary>Information about file or directory comparison progress.</summary>
public readonly record struct DiffProgress(long ProcessedBytes, int ComparedFiles);

public static partial class Diff
{
    /// <summary>Compares byte arrays by offset.</summary>
    public static DiffResult CompareBinary(byte[] first, byte[] second, DiffOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return CompareBinary(first.AsSpan(), second.AsSpan(), options);
    }

    /// <summary>Compares contiguous byte sequences by offset and reports changed ranges.</summary>
    public static DiffResult CompareBinary(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, DiffOptions? options = null)
    {
        var settings = Settings(options);
        var ranges = new BinaryRanges(settings, new ChangeBuffer(settings));
        ranges.Add(first, second, 0);
        return ranges.Finish();
    }

    /// <summary>Compares memory buffers by offset.</summary>
    public static DiffResult CompareBinary(ReadOnlyMemory<byte> first, ReadOnlyMemory<byte> second, DiffOptions? options = null) =>
        CompareBinary(first.Span, second.Span, options);

    /// <summary>Compares readable streams from their current positions, leaving both open.</summary>
    public static DiffResult CompareBinary(Stream first, Stream second, DiffOptions? options = null) =>
        CompareStreamsAsync(first, second, Settings(options), false, null, default).GetAwaiter().GetResult();

    /// <summary>Compares readable streams asynchronously, leaving both open.</summary>
    public static ValueTask<DiffResult> CompareBinaryAsync(Stream first, Stream second, DiffOptions? options = null,
        CancellationToken cancellationToken = default, IProgress<DiffProgress>? progress = null) =>
        CompareStreamsAsync(first, second, Settings(options), true, progress, cancellationToken);

    /// <summary>Compares files using a decoded or streaming binary mode.</summary>
    public static DiffResult CompareFiles(string first, string second, FileDiffOptions? options = null) =>
        FileCoreAsync(first, second, options, false, null, default).GetAwaiter().GetResult();

    /// <summary>Compares files with cancellable asynchronous I/O.</summary>
    public static ValueTask<DiffResult> CompareFilesAsync(string first, string second, FileDiffOptions? options = null,
        CancellationToken cancellationToken = default, IProgress<DiffProgress>? progress = null) =>
        FileCoreAsync(first, second, options, true, progress, cancellationToken);

    private static async ValueTask<DiffResult> FileCoreAsync(string first, string second, FileDiffOptions? options,
        bool async, IProgress<DiffProgress>? progress, CancellationToken token)
    {
        options ??= new FileDiffOptions();
        if (!Enum.IsDefined(options.Mode))
            throw new ArgumentException("Unknown file comparison mode.");
        token.ThrowIfCancellationRequested();
        var settings = Settings(options.Comparison);
        using var a = Open(first, async);
        using var b = Open(second, async);
        if (options.Mode == FileDiffMode.Binary || options.Mode == FileDiffMode.Auto &&
            (a.Length > settings.MaxInputSize || b.Length > settings.MaxInputSize))
            return await CompareStreamsAsync(a, b, settings, async, progress, token).ConfigureAwait(false);

        var left = await ReadWithin(a, settings.MaxInputSize, async, token).ConfigureAwait(false);
        var right = await ReadWithin(b, settings.MaxInputSize, async, token).ConfigureAwait(false);
        if (left is null || right is null)
        {
            if (options.Mode == FileDiffMode.Auto)
                return await BinaryFallback().ConfigureAwait(false);
            var exceeded = new ChangeBuffer(settings);
            exceeded.FinishEarly(DiffLimit.InputSize);
            return exceeded.ToResult();
        }
        progress?.Report(new DiffProgress((long)left.Length + right.Length, 2));
        token.ThrowIfCancellationRequested();

        var before = Decode(left);
        var after = Decode(right);
        if (before is null || after is null)
        {
            if (options.Mode == FileDiffMode.Auto)
                return CompareBinary(left, right, settings);
            throw new FormatException("A file is not valid UTF-8 or BOM-marked Unicode text.");
        }

        var extension = Path.GetExtension(first).ToLowerInvariant();
        if ((options.Mode is FileDiffMode.Structural or FileDiffMode.Auto) &&
            string.Equals(extension, Path.GetExtension(second), StringComparison.OrdinalIgnoreCase) && extension is ".json" or ".xml")
        {
            try
            {
                return extension == ".json" ? CompareJson(before, after, settings) :
                    CompareXml(before, after, new XmlDiffOptions { Comparison = settings });
            }
            catch (FormatException) when (options.Mode == FileDiffMode.Auto)
            {
                // A file extension is a hint. Decoded text remains an available fallback.
            }
        }
        if (options.Mode == FileDiffMode.Structural)
            throw new FormatException("Structural file comparison requires matching JSON or XML extensions.");

        return CompareText(before, after, new TextDiffOptions { Comparison = settings, IgnoreLineEndings = options.IgnoreLineEndings }).Summary;

        ValueTask<DiffResult> BinaryFallback()
        {
            a.Position = 0;
            b.Position = 0;
            return CompareStreamsAsync(a, b, settings, async, progress, token);
        }
    }

    internal static FileStream Open(string path, bool async)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var attributes = File.GetAttributes(path);
        if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
            throw new IOException("Comparison requires a regular file rather than a directory or symbolic link.");
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024,
            FileOptions.SequentialScan | (async ? FileOptions.Asynchronous : FileOptions.None));
    }

    private static async ValueTask<byte[]?> ReadWithin(FileStream stream, int limit, bool async, CancellationToken token)
    {
        if (stream.Length > limit)
            return null;
        using var data = new MemoryStream((int)stream.Length);
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var allowed = Math.Min(buffer.Length, limit + 1 - (int)data.Length);
                var count = async ? await stream.ReadAsync(buffer.AsMemory(0, allowed), token).ConfigureAwait(false) : stream.Read(buffer, 0, allowed);
                if (count == 0)
                    return data.ToArray();
                if (data.Length + count > limit)
                    return null;
                data.Write(buffer, 0, count);
            }
        }
        finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
    }

    private static string? Decode(ReadOnlySpan<byte> bytes)
    {
        Encoding encoding = new UTF8Encoding(false, true);
        var skip = 0;
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xff, 0xfe, 0, 0]))
            (encoding, skip) = (new UTF32Encoding(false, true, true), 4);
        else if (bytes.StartsWith((ReadOnlySpan<byte>)[0, 0, 0xfe, 0xff]))
            (encoding, skip) = (new UTF32Encoding(true, true, true), 4);
        else if (bytes.StartsWith((ReadOnlySpan<byte>)[0xff, 0xfe]))
            (encoding, skip) = (new UnicodeEncoding(false, true, true), 2);
        else if (bytes.StartsWith((ReadOnlySpan<byte>)[0xfe, 0xff]))
            (encoding, skip) = (new UnicodeEncoding(true, true, true), 2);
        else if (bytes.StartsWith((ReadOnlySpan<byte>)[0xef, 0xbb, 0xbf]))
            skip = 3;
        else if (bytes.Contains((byte)0))
            return null;

        try { return encoding.GetString(bytes[skip..]); }
        catch (DecoderFallbackException) { return null; }
    }

    private static async ValueTask<DiffResult> CompareStreamsAsync(Stream first, Stream second, DiffOptions settings,
        bool async, IProgress<DiffProgress>? progress, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (ReferenceEquals(first, second) || !first.CanRead || !second.CanRead)
            throw new ArgumentException("Supply two distinct readable streams.");

        var changes = new ChangeBuffer(settings);
        var ranges = new BinaryRanges(settings, changes);
        const int block = 64 * 1024;
        var a = ArrayPool<byte>.Shared.Rent(block);
        var b = ArrayPool<byte>.Shared.Rent(block);
        try
        {
            long offset = 0;
            while (!ranges.Stopped)
            {
                token.ThrowIfCancellationRequested();
                var aCount = await Read(first, a, block, async, token).ConfigureAwait(false);
                var bCount = await Read(second, b, block, async, token).ConfigureAwait(false);
                if (aCount == 0 && bCount == 0)
                    break;

                ranges.Add(a.AsSpan(0, aCount), b.AsSpan(0, bCount), offset);
                offset += Math.Max(aCount, bCount);
                progress?.Report(new DiffProgress(offset, 0));
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(a, clearArray: true);
            ArrayPool<byte>.Shared.Return(b, clearArray: true);
        }
        return ranges.Finish();
    }

    private static ValueTask<int> Read(Stream stream, byte[] buffer, int count, bool async, CancellationToken token) => async
        ? stream.ReadAtLeastAsync(buffer.AsMemory(0, count), count, false, token)
        : ValueTask.FromResult(stream.ReadAtLeast(buffer.AsSpan(0, count), count, false));
}

internal sealed class BinaryRanges(DiffOptions settings, ChangeBuffer changes)
{
    private const int Preview = 16;
    private readonly byte[] oldBytes = new byte[Preview];
    private readonly byte[] newBytes = new byte[Preview];
    private long start;
    private long length;
    private DiffChangeKind kind;

    public bool Stopped => changes.Stopped;

    public void Add(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right, long offset)
    {
        if (changes.Stopped)
            return;
        if (left.SequenceEqual(right))
        {
            Flush();
            return;
        }

        for (var index = 0; index < Math.Max(left.Length, right.Length) && !changes.Stopped; index++)
        {
            var hasLeft = index < left.Length;
            var hasRight = index < right.Length;
            if (hasLeft && hasRight && left[index] == right[index])
            {
                Flush();
                continue;
            }
            var type = hasLeft && hasRight ? DiffChangeKind.Modified : hasLeft ? DiffChangeKind.Removed : DiffChangeKind.Added;
            if (length != 0 && type != kind)
                Flush();
            if (changes.Stopped)
                break;
            if (length == 0)
            {
                start = offset + index;
                kind = type;
            }
            if (length < Preview)
            {
                if (hasLeft)
                    oldBytes[length] = left[index];
                if (hasRight)
                    newBytes[length] = right[index];
            }
            length++;
            if (settings.StopAfterFirstDifference)
                Flush();
        }
    }

    public DiffResult Finish()
    {
        Flush();
        return changes.ToResult();
    }

    private void Flush()
    {
        if (length == 0 || changes.Stopped)
            return;

        var path = DiffPath.Root.Index(start);
        var masked = Comparison.IsRedacted(path, settings);
        changes.Add(new DiffChange(path, kind,
            kind == DiffChangeKind.Added ? DiffValue.Missing : Display(oldBytes),
            kind == DiffChangeKind.Removed ? DiffValue.Missing : Display(newBytes))
        { ByteCount = length });
        length = 0;

        DiffValue Display(byte[] bytes) => masked ? DiffValue.Redacted :
            DiffValue.Display(Convert.ToHexString(bytes.AsSpan(0, (int)Math.Min(Preview, length))) +
                (length > Preview ? "…" : "") + " (" + length.ToString(CultureInfo.InvariantCulture) + " bytes)");
    }
}
