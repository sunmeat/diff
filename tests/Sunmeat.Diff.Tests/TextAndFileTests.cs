using System.Globalization;
using System.Text;

namespace Sunmeat.Diff.Tests;

public sealed class TextTests
{
    [Fact]
    public void UnifiedHunksHaveStandardRangesAndContext()
    {
        var result = Diff.CompareText("north\nold\nsouth\n", "north\nnew\nsouth\n");
        Assert.Equal(1, result.Summary.AddedCount);
        Assert.Equal(1, result.Summary.RemovedCount);
        var patch = result.ToUnifiedDiff("a.txt", "b.txt");
        Assert.Equal("--- a.txt\n+++ b.txt\n@@ -1,3 +1,3 @@\n north\n-old\n+new\n south\n", patch);

        Assert.Contains("@@ -0,0 +1,1 @@", Diff.CompareText("", "add").ToUnifiedDiff(), StringComparison.Ordinal);
        Assert.Contains("\\ No newline at end of file", Diff.CompareText("before", "after").ToUnifiedDiff(), StringComparison.Ordinal);

        var regions = Diff.CompareText("a\nx\ny\nz\nb\n", "A\nx\ny\nz\nB\n", new TextDiffOptions { ContextLines = 0 });
        Assert.Contains("@@ -1,1 +1,1 @@", regions.ToUnifiedDiff(), StringComparison.Ordinal);
        Assert.Contains("@@ -5,1 +5,1 @@", regions.ToUnifiedDiff(), StringComparison.Ordinal);
        Assert.Empty(Diff.CompareText("same\n", "same\n").ToUnifiedDiff());
    }

    [Fact]
    public void MatchingOptionsSupportWhitespaceNewlinesAndUnicodeNormalization()
    {
        Assert.False(Diff.CompareText("a\r\nb\r\n", "a\nb\n").AreEqual);
        Assert.True(Diff.CompareText("a\r\nb\r\n", "a\nb\n", new TextDiffOptions { IgnoreLineEndings = true }).AreEqual);
        Assert.False(Diff.CompareText("a\r\n", "a", new TextDiffOptions { IgnoreLineEndings = true }).AreEqual);
        Assert.True(Diff.CompareText(" a \n\n", "A\n", new TextDiffOptions
        {
            IgnoreEmptyLines = true,
            Comparison = new DiffOptions { IgnoreWhitespace = true, IgnoreCase = true }
        }).AreEqual);
        Assert.True(Diff.CompareText("і\u0308", "ї", new TextDiffOptions
        {
            Mode = TextDiffMode.Grapheme,
            Normalize = NormalizationForm.FormC
        }).AreEqual);
    }

    [Theory]
    [InlineData(TextDiffMode.Rune, "😀", "😁", 2)]
    [InlineData(TextDiffMode.Grapheme, "👩‍💻", "👩‍🔬", 2)]
    [InlineData(TextDiffMode.Word, "Hello, world!", "Hello, Sunmeat!", 2)]
    [InlineData(TextDiffMode.Line, "京都\nКиїв", "京都\nدبي", 2)]
    public void TextGranularitiesKeepLogicalBoundaries(TextDiffMode mode, string a, string b, int expected)
    {
        var changes = Diff.CompareText(a, b, mode);
        Assert.Equal(expected, changes.Summary.ChangeCount);
        Assert.DoesNotContain("\uFFFD", changes.Summary.ToText(), StringComparison.Ordinal);
    }

    [Fact]
    public void TextFallbackStillReportsEditsAndProtectsRedactedTokens()
    {
        var result = Diff.CompareText("a\nb\nc\n", "d\ne\nf\n", new TextDiffOptions { MaxMatrixCells = 1 });
        Assert.False(result.IsMinimal);
        Assert.Equal(6, result.Summary.ChangeCount);
        Assert.Contains("-a", result.ToUnifiedDiff(), StringComparison.Ordinal);
        var hidden = Diff.CompareText("private old value", "private new value", new TextDiffOptions
        {
            Comparison = new DiffOptions { RedactPath = _ => true }
        });
        Assert.DoesNotContain("private", hidden.ToInlineDiff(), StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => hidden.ToUnifiedDiff());
        var limited = Diff.CompareText("a", "b", new TextDiffOptions { Comparison = new DiffOptions { MaxChanges = 1 } });
        Assert.True(limited.Summary.IsIncomplete);
        Assert.Throws<InvalidOperationException>(() => limited.ToUnifiedDiff());
    }
}

public sealed class FileIntegrationTests
{
    [Fact]
    public async Task BinaryComparisonStreamsAcrossBuffersWithExactOffsetsAndIndependentPreviews()
    {
        var a = new byte[128 * 1024];
        var b = new byte[a.Length + 1];
        b[65535] = 0xAB;
        b[65536] = 0xBC;
        b[^1] = 0xCC;
        using var first = new MemoryStream(a);
        using var second = new SmallReads(b);
        var result = await Diff.CompareBinaryAsync(first, second);
        Assert.Equal(2, result.ChangeCount);
        Assert.Equal("[65535]", result.Changes[0].Path.ToString());
        Assert.Equal(2, result.Changes[0].ByteCount);
        Assert.StartsWith("ABBC", result.Changes[0].NewValue.Text);
        Assert.Equal(DiffChangeKind.Added, result.Changes[1].Kind);
        Assert.True(first.CanRead);
        Assert.True(second.CanRead);
        b[65535] = 0;
        Assert.StartsWith("ABBC", result.Changes[0].NewValue.Text);
    }

    [Fact]
    public void BinaryHandlesRemovedBytesAndFirstDifferencePolicy()
    {
        Assert.True(Diff.CompareBinary(new ReadOnlyMemory<byte>([1, 2]), new ReadOnlyMemory<byte>([1, 2])).AreEqual);
        var result = Diff.CompareBinary(new byte[] { 1, 2 }, new byte[] { 1 });
        Assert.Equal(DiffChangeKind.Removed, Assert.Single(result.Changes).Kind);
        Assert.False(result.Changes[0].NewValue.IsPresent);
        Assert.Equal(DiffLimit.FirstDifference, Diff.CompareBinary(new byte[] { 1, 2 }, new byte[] { 0, 2 },
            new DiffOptions { StopAfterFirstDifference = true }).Limit);
    }

    [Fact]
    public async Task FileModesHandleBomStructuralHintsAndBinaryFallback()
    {
        using var workspace = new Workspace();
        var left = workspace.PathFor("old.json");
        var right = workspace.PathFor("new.json");
        await File.WriteAllTextAsync(left, "{\"a\":1,\"b\":2}", Encoding.Unicode);
        await File.WriteAllTextAsync(right, "{\"b\":2,\"a\":1}", new UTF8Encoding(true));
        Assert.True((await Diff.CompareFilesAsync(left, right)).AreEqual);
        Assert.False(Diff.CompareFiles(left, right, new FileDiffOptions { Mode = FileDiffMode.Text }).AreEqual);

        await File.WriteAllTextAsync(left, "invalid json\r\n");
        await File.WriteAllTextAsync(right, "invalid json\n");
        Assert.True(Diff.CompareFiles(left, right).AreEqual);
        Assert.Throws<FormatException>(() => Diff.CompareFiles(left, right, new FileDiffOptions { Mode = FileDiffMode.Structural }));
        var clipped = await Diff.CompareFilesAsync(left, right,
            new FileDiffOptions { Mode = FileDiffMode.Text, Comparison = new DiffOptions { MaxInputSize = 2 } });
        Assert.Equal(DiffLimit.InputSize, clipped.Limit);

        await File.WriteAllBytesAsync(left, [0xff, 0x00, 0xf0]);
        await File.WriteAllBytesAsync(right, [0xff, 0x00, 0xf0]);
        Assert.True((await Diff.CompareFilesAsync(left, right)).AreEqual);
        Assert.Throws<FormatException>(() => Diff.CompareFiles(left, right, new FileDiffOptions { Mode = FileDiffMode.Text }));
    }

    [Fact]
    public async Task DirectoryComparisonFindsUniqueRenamesAndIgnoresExcludedFiles()
    {
        using var workspace = new Workspace();
        var a = Directory.CreateDirectory(workspace.PathFor("a")).FullName;
        var b = Directory.CreateDirectory(workspace.PathFor("b")).FullName;
        Directory.CreateDirectory(Path.Combine(a, "obj"));
        Directory.CreateDirectory(Path.Combine(b, "nested"));
        await File.WriteAllTextAsync(Path.Combine(a, "old.txt"), "renamed");
        await File.WriteAllTextAsync(Path.Combine(b, "new.txt"), "renamed");
        await File.WriteAllTextAsync(Path.Combine(a, "moving.txt"), "moved");
        await File.WriteAllTextAsync(Path.Combine(b, "nested", "moving.txt"), "moved");
        await File.WriteAllTextAsync(Path.Combine(a, "obj", "hidden.txt"), "excluded");
        await File.WriteAllTextAsync(Path.Combine(a, "debug.log"), "excluded");
        await File.WriteAllTextAsync(Path.Combine(a, "samepath.txt"), "one");
        await File.WriteAllTextAsync(Path.Combine(b, "samepath.txt"), "two");
        var progress = new ProgressCollector();
        var result = await Diff.CompareDirectoriesAsync(a, b, new DirectoryDiffOptions
        {
            DetectRenames = true,
            Exclude = ["obj/**", "*.log"]
        }, progress: progress);
        Assert.Equal(1, result.RenamedCount);
        Assert.Equal(1, result.MovedCount);
        Assert.Equal(1, result.AddedCount);
        Assert.Equal(1, result.ModifiedCount);
        Assert.Contains(result.Changes, item => item.OldPath?.ToString().Contains("old.txt", StringComparison.Ordinal) == true);
        Assert.DoesNotContain("hidden.txt", result.ToText(), StringComparison.Ordinal);
        Assert.NotEmpty(progress.Updates);
    }

    [Fact]
    public async Task DirectoryRenameDetectionLeavesAmbiguousContentAsAddsAndRemoves()
    {
        using var workspace = new Workspace();
        var a = Directory.CreateDirectory(workspace.PathFor("a")).FullName;
        var b = Directory.CreateDirectory(workspace.PathFor("b")).FullName;
        await File.WriteAllTextAsync(Path.Combine(a, "a"), "same");
        await File.WriteAllTextAsync(Path.Combine(a, "b"), "same");
        await File.WriteAllTextAsync(Path.Combine(b, "c"), "same");
        if (!OperatingSystem.IsWindows())
            Directory.CreateSymbolicLink(Path.Combine(a, "loop"), a);
        var result = Diff.CompareDirectories(a, b, new DirectoryDiffOptions { DetectRenames = true });
        Assert.Equal(1, result.AddedCount);
        Assert.Equal(2, result.RemovedCount);
        Assert.Equal(0, result.RenamedCount);
    }

    [Fact]
    public async Task FileDirectoryAndReportOperationsObserveCancellation()
    {
        using var workspace = new Workspace();
        var a = workspace.PathFor("a.txt");
        var b = workspace.PathFor("b.txt");
        await File.WriteAllTextAsync(a, "old");
        await File.WriteAllTextAsync(b, "new");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Diff.CompareFilesAsync(a, b, cancellationToken: cancellation.Token).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Diff.CompareDirectoriesAsync(workspace.Path, workspace.Path, cancellationToken: cancellation.Token).AsTask());
        var report = Diff.Compare(1, 2, new DiffOptions { Culture = CultureInfo.GetCultureInfo("fr-FR") });
        await report.SaveAsync(workspace.PathFor("result.html"));
        Assert.Contains("<!doctype html>", await File.ReadAllTextAsync(workspace.PathFor("result.html")));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => report.SaveAsync(a, cancellationToken: cancellation.Token));
        Assert.Throws<ArgumentException>(() => report.Save(workspace.PathFor("unknown.data")));
    }

    [Fact]
    public async Task DirectoryMetadataAndShallowModesUseExplicitPolicies()
    {
        using var workspace = new Workspace();
        var first = Directory.CreateDirectory(workspace.PathFor("first")).FullName;
        var second = Directory.CreateDirectory(workspace.PathFor("second")).FullName;
        Directory.CreateDirectory(Path.Combine(first, "sub"));
        Directory.CreateDirectory(Path.Combine(second, "sub"));
        await File.WriteAllTextAsync(Path.Combine(first, "sub", "only-here"), "Nested contents");
        var a = Path.Combine(first, "file.bin");
        var b = Path.Combine(second, "file.bin");
        await File.WriteAllBytesAsync(a, [1]);
        await File.WriteAllBytesAsync(b, [2]);
        File.SetLastWriteTimeUtc(a, new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(b, new DateTime(2025, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        var config = new DirectoryDiffOptions { Recursive = false, CompareFileContents = false, CompareMetadata = true };
        Assert.Equal(DiffChangeKind.MetadataChanged, Assert.Single(Diff.CompareDirectories(first, second, config).Changes).Kind);
        Assert.True(Diff.CompareDirectories(first, second, config with { CompareMetadata = false }).AreEqual);
        Assert.Throws<ArgumentException>(() => Diff.CompareDirectories(first, second, config with { Exclude = [""] }));
    }

    [Fact]
    public async Task BufferedAutoModeFallsBackToStreamingAndReportsProgress()
    {
        using var workspace = new Workspace();
        var a = workspace.PathFor("a.bin");
        var b = workspace.PathFor("b.bin");
        await File.WriteAllBytesAsync(a, new byte[128_000]);
        var target = new byte[128_001];
        target[^1] = 42;
        await File.WriteAllBytesAsync(b, target);
        var progress = new ProgressCollector();
        var result = await Diff.CompareFilesAsync(a, b, new FileDiffOptions { Comparison = new DiffOptions { MaxInputSize = 100 } },
            progress: progress);
        Assert.Equal("[128000]", Assert.Single(result.Changes).Path.ToString());
        Assert.Equal(128_001, progress.Updates[^1].ProcessedBytes);
    }

    [Fact]
    public void ReportSaveSupportsEveryDocumentedExtension()
    {
        using var workspace = new Workspace();
        var result = Diff.Compare(1, 2, new DiffOptions { Culture = CultureInfo.GetCultureInfo("en-US") });
        var files = new Dictionary<string, string>
        {
            [".txt"] = "Comparison complete",
            [".json"] = "\"schemaVersion\":1",
            [".md"] = "# Comparison complete",
            [".csv"] = "path,kind,before,after",
            [".htm"] = "<!doctype html>"
        };
        foreach (var (extension, marker) in files)
        {
            var path = workspace.PathFor("report" + extension);
            result.Save(path);
            Assert.Contains(marker, File.ReadAllText(path), StringComparison.Ordinal);
        }
        Assert.DoesNotContain("id=\"changes\"", Diff.Compare(1, 1).ToHtml(), StringComparison.Ordinal);
    }

    private sealed class ProgressCollector : IProgress<DiffProgress>
    {
        public List<DiffProgress> Updates { get; } = [];
        public void Report(DiffProgress value) => Updates.Add(value);
    }

    private sealed class SmallReads(byte[] bytes) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(101, buffer.Length)], cancellationToken);
    }

    private sealed class Workspace : IDisposable
    {
        private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("diff-tests-");
        public string Path => root.FullName;
        public string PathFor(string file) => System.IO.Path.Combine(root.FullName, file);
        public void Dispose() => root.Delete(recursive: true);
    }
}
