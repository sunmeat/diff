using System.Text.Json;

namespace Sunmeat.Diff.Tests;

public sealed class BoundaryTests
{
    [Fact]
    public void RandomizedStructuredPatchesRoundTripInBothDirections()
    {
        var random = new Random(0x44494646);
        for (var iteration = 0; iteration < 100; iteration++)
        {
            var first = MakeDocument(random);
            var second = MakeDocument(random);
            var patch = Diff.CreateJsonPatch(first, second);
            var updated = Diff.ApplyJsonPatch(first, patch);
            Assert.True(Diff.CompareJson(second, updated).AreEqual);
            var undo = Diff.ReverseJsonPatch(first, patch);
            Assert.True(Diff.CompareJson(first, Diff.ApplyJsonPatch(updated, undo)).AreEqual);
        }
    }

    [Fact]
    public void ReportBudgetStopsBeforeRetainingAnOversizedPath()
    {
        var path = new string('x', 160);
        var input = JsonSerializer.Serialize(new Dictionary<string, int> { [path] = 1 });
        var result = Diff.CompareJson(input, "{}", new DiffOptions { MaxReportCharacters = 64 });
        Assert.Equal(DiffLimit.ReportSize, result.Limit);
        Assert.False(result.AreEqual);
        Assert.Empty(result.Changes);
        Assert.DoesNotContain(path, result.ToHtml(), StringComparison.Ordinal);
    }

    [Fact]
    public void CollectionOverloadHonorsElementTypePolicyAndIgnoresContainerImplementation()
    {
        IEnumerable<object> first = new object[] { 2 };
        IEnumerable<object> second = new List<object> { 2L };
        Assert.Equal(DiffChangeKind.TypeChanged, Assert.Single(Diff.CompareCollections(first, second).Changes).Kind);
        Assert.True(Diff.CompareCollections(first, second, new DiffOptions { CompareRuntimeTypes = false }).AreEqual);
    }

    [Fact]
    public void SensitiveXmlCdataAndNestedTextRemainMasked()
    {
        var options = new XmlDiffOptions { PreserveCdata = true };
        var before = "<root><Password><child><![CDATA[secret-first]]></child></Password></root>";
        var after = "<root><Password><child><![CDATA[secret-second]]></child></Password></root>";
        var change = Assert.Single(Diff.CompareXml(before, after, options).Changes);
        Assert.True(change.OldValue.IsRedacted);
        Assert.True(change.NewValue.IsRedacted);
    }

    [Fact]
    public void DictionaryPathsDistinguishStringAndNumericKeysWithTheSameDisplayLabel()
    {
        var before = new Dictionary<object, int> { ["1"] = 1, [1] = 2 };
        var after = new Dictionary<object, int> { ["1"] = 4, [1] = 5 };
        var changes = Diff.Compare(before, after).Changes;
        Assert.Equal(2, changes.Length);
        Assert.NotEqual(changes[0].Path, changes[1].Path);
        var indexed = Assert.Single(changes.Where(item => item.Path.Segments[0].KeyType == "System.Int32"));
        Assert.Throws<InvalidOperationException>(indexed.Path.ToJsonPointer);
    }

    [Fact]
    public void BoundedObjectTraversalDoesNotReadGettersBeyondTheConfiguredDepth()
    {
        var first = new { Child = new ThrowingGetter() };
        var second = new { Child = new ThrowingGetter() };
        var result = Diff.Compare(first, second, new DiffOptions { MaxDepth = 1 });
        Assert.Equal(DiffLimit.Depth, result.Limit);
    }

    [Fact]
    public void AdjacentXmlTextFragmentsCompareAsOneTextNode()
    {
        var fragments = string.Concat(Enumerable.Repeat("<![CDATA[abc]]>", 2048));
        var text = string.Concat(Enumerable.Repeat("abc", 2048));
        Assert.True(Diff.CompareXml($"<root>{fragments}</root>", $"<root>{text}</root>").AreEqual);
    }

    private sealed class ThrowingGetter
    {
        public int Value => throw new InvalidOperationException();
    }

    [Fact]
    public void DefaultValueComparisonIsReflexiveAndSymmetricForGeneratedArrays()
    {
        var random = new Random(0x4F424A);
        for (var iteration = 0; iteration < 100; iteration++)
        {
            var first = Enumerable.Range(0, random.Next(16)).Select(_ => random.Next(4)).ToArray();
            var second = Enumerable.Range(0, random.Next(16)).Select(_ => random.Next(4)).ToArray();
            var policy = new DiffOptions { IgnoreCollectionOrder = true };
            Assert.True(Diff.AreEqual(first, first.ToArray(), policy));
            Assert.Equal(Diff.AreEqual(first, second, policy), Diff.AreEqual(second, first, policy));
            Assert.Equal(first.Order().SequenceEqual(second.Order()), Diff.AreEqual(first, second, policy));
        }
    }

    [Fact]
    public void JsonAndXmlRejectOrMarkOversizedInputBeforeComparison()
    {
        Assert.Throws<FormatException>(() => Diff.CompareJson("\"\ud800\"", "null"));
        Assert.Throws<FormatException>(() => Diff.CompareJson("\"\\ud800\"", "null"));
        Assert.Equal(DiffLimit.InputSize, Diff.CompareXml("<root/>", "<root/>",
            new XmlDiffOptions { Comparison = new DiffOptions { MaxInputSize = 5 } }).Limit);
        Assert.Equal(DiffLimit.Depth, Diff.CompareXml("<a><b><c/></b></a>", "<a/>",
            new XmlDiffOptions { Comparison = new DiffOptions { MaxDepth = 1 } }).Limit);
    }

    [Fact]
    public void StrictJsonPatchCanCopyTheRootAndMoveToTheSamePointer()
    {
        const string patch = """
            [{"op":"move","from":"/a","path":"/a"},{"op":"copy","from":"","path":"/copy"}]
            """;
        var result = Diff.ApplyJsonPatch("""{"a":1}""", patch);
        Assert.True(Diff.CompareJson("""{"a":1,"copy":{"a":1}}""", result).AreEqual);
        Assert.Throws<FormatException>(() => Diff.ApplyJsonPatch("{}", "{}"));
        Assert.Throws<FormatException>(() => Diff.ApplyJsonPatch("{}", "[0]"));
        Assert.Equal("[]", Diff.CreateJsonPatch("[]", "[]"));
    }

    private static string MakeDocument(Random random)
    {
        var properties = new Dictionary<string, object?>();
        foreach (var key in new[] { "", "~meta", "parts/items", "Name", "name", "null" })
        {
            switch (random.Next(4))
            {
                case 0: properties[key] = null; break;
                case 1: properties[key] = random.Next(-1000, 1000); break;
                case 2: properties[key] = Enumerable.Range(0, random.Next(7)).Select(_ => random.Next(15)).ToArray(); break;
            }
        }
        return JsonSerializer.Serialize(properties);
    }
}
