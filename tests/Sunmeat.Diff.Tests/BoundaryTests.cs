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
