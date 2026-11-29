using System.Text.Json;

namespace Sunmeat.Diff.Tests;

public sealed class DocumentAndPatchTests
{
    [Theory]
    [InlineData("{\"x\":1,\"y\":true}", " { \"y\": true, \"x\": 1.0 } ", true)]
    [InlineData("[1e+3, 0.000]", "[1000, -0]", true)]
    [InlineData("1e1000", "10e999", true)]
    [InlineData("9007199254740993", "9007199254740992", false)]
    [InlineData("{\"item\":null}", "{}", false)]
    [InlineData("[1,2]", "[2,1]", false)]
    [InlineData("{\"Case\":1}", "{\"case\":1}", false)]
    public void JsonComparisonHonorsStructuralSemantics(string first, string second, bool equal) =>
        Assert.Equal(equal, Diff.CompareJson(first, second).AreEqual);

    [Fact]
    public void JsonSetsUseMultisetSemanticsAndMaskNamedSubtrees()
    {
        const string a = """{"Password":{"confidentialName":1},"Values":[1,2,1]}""";
        const string b = """{"Password":{"confidentialName":2},"Values":[1.0,1,2]}""";
        var result = Diff.CompareJson(a, b, new DiffOptions { IgnoreCollectionOrder = true });
        var change = Assert.Single(result.Changes);
        Assert.True(change.OldValue.IsRedacted);
        Assert.Equal("Password", change.Path.ToString());
        Assert.DoesNotContain("confidentialName", result.ToJson(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{\"a\":1,\"a\":2}")]
    [InlineData("{\"a\":1,\"\\u0061\":2}")]
    [InlineData("[1,")]
    [InlineData("{\"a\":1,}")]
    [InlineData("// comment\n1")]
    public void InvalidOrDuplicateJsonIsRejected(string first) => Assert.Throws<FormatException>(() => Diff.CompareJson(first, "null"));

    [Fact]
    public void JsonRespectsDepthInputWorkAndCollectionLimits()
    {
        Assert.Equal(DiffLimit.Depth, Diff.CompareJson("[[[1]]]", "[[[1]]]", new DiffOptions { MaxDepth = 2 }).Limit);
        Assert.Equal(DiffLimit.InputSize, Diff.CompareJson("[1]", "[1]", new DiffOptions { MaxInputSize = 2 }).Limit);
        Assert.Equal(DiffLimit.Collection, Diff.CompareJson("[1,2]", "[]", new DiffOptions { MaxCollectionSize = 1 }).Limit);
        Assert.Equal(DiffLimit.Work, Diff.CompareJson("{\"a\":1}", "{\"a\":1}", new DiffOptions { MaxNodes = 1 }).Limit);
    }

    [Theory]
    [InlineData("<n:x xmlns:n='urn:test' a='1' b='2' />", "<t:x xmlns:t='urn:test' b='2' a='1'/>", true)]
    [InlineData("<x xmlns='urn:a'/>", "<x xmlns='urn:b'/>", false)]
    [InlineData("<x>\n  <a/>\n</x>", "<x><a/></x>", true)]
    [InlineData("<x>a <a/> b</x>", "<x>a<a/> b</x>", false)]
    [InlineData("<x xml:space='preserve'> <a/></x>", "<x xml:space='preserve'><a/></x>", false)]
    [InlineData("<x>abc</x>", "<x>a<![CDATA[b]]>c</x>", true)]
    [InlineData("<x><a/><b/></x>", "<x><b/><a/></x>", false)]
    [InlineData("<?state before?><x/>", "<?state after?><x/>", false)]
    public void XmlComparisonHonorsExpandedNamesAndMixedContent(string first, string second, bool equal) =>
        Assert.Equal(equal, Diff.CompareXml(first, second).AreEqual);

    [Fact]
    public void XmlPoliciesControlCommentsCdataAndAttributes()
    {
        Assert.True(Diff.CompareXml("<x><!--a--></x>", "<x><!--b--></x>", new XmlDiffOptions { IgnoreComments = true }).AreEqual);
        Assert.False(Diff.CompareXml("<x>str</x>", "<x><![CDATA[str]]></x>", new XmlDiffOptions { PreserveCdata = true }).AreEqual);
        Assert.False(Diff.CompareXml("<x a='1' b='2'/>", "<x b='2' a='1'/>", new XmlDiffOptions { IgnoreAttributeOrder = false }).AreEqual);
        var result = Diff.CompareXml("<x secret='before-secret'><Password>hidden-before</Password></x>",
            "<x secret='after-secret'><Password>hidden-after</Password></x>");
        Assert.Equal(2, result.Changes.Count(change => change.NewValue.IsRedacted));
        Assert.DoesNotContain("after-secret", result.ToJson(), StringComparison.Ordinal);
        Assert.DoesNotContain("hidden-after", result.ToHtml(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("<!DOCTYPE x [<!ENTITY test 'example'>]><x>&test;</x>")]
    [InlineData("<x><z/>")]
    [InlineData("<x/><y/>")]
    [InlineData("")]
    public void XmlRejectsDtdAndMalformedDocuments(string xml) => Assert.Throws<FormatException>(() => Diff.CompareXml(xml, "<x/>"));

    [Fact]
    public void JsonPatchIsReversibleAcrossEscapesArraysAndExplicitNull()
    {
        const string old = """{"":7,"a~/b":[0,1,2],"delete":null}""";
        const string target = """{"":null,"a~/b":[1],"create":null}""";
        var patch = Diff.CreateJsonPatch(old, target);
        Assert.Contains("/a~0~1b/", patch, StringComparison.Ordinal);
        Assert.True(Diff.CompareJson(target, Diff.ApplyJsonPatch(old, patch)).AreEqual);
        var inverse = Diff.ReverseJsonPatch(old, patch);
        Assert.True(Diff.CompareJson(old, Diff.ApplyJsonPatch(target, inverse)).AreEqual);
    }

    [Fact]
    public void JsonPatchAppliesAllSixRfcOperations()
    {
        const string patch = """
            [
              {"op":"test","path":"/number","value":1.00},
              {"op":"copy","from":"/items/1","path":"/other"},
              {"op":"move","from":"/items/0","path":"/items/2"},
              {"op":"remove","path":"/number"},
              {"op":"replace","path":"/items/0","value":null},
              {"op":"add","path":"/items/-","value":4}
            ]
            """;
        var output = Diff.ApplyJsonPatch("""{"items":[0,1,2],"number":1}""", patch);
        Assert.True(Diff.CompareJson("""{"items":[null,2,0,4],"other":1}""", output).AreEqual);
        Assert.Equal("null", Diff.ApplyJsonPatch("[]", """[{"op":"replace","path":"","value":null}]"""));
        Assert.Equal("[5]", Diff.ApplyJsonPatch("{}", """[{"op":"remove","path":""},{"op":"add","path":"","value":[5]}]"""));
    }

    [Theory]
    [InlineData("""[{"op":"test","path":"/a","value":2}]""")]
    [InlineData("""[{"op":"remove","path":"/missing"}]""")]
    [InlineData("""[{"op":"replace","path":"/missing","value":null}]""")]
    [InlineData("""[{"op":"remove","path":"/items/01"}]""")]
    [InlineData("""[{"op":"remove","path":"/items/-"}]""")]
    [InlineData("""[{"op":"move","from":"/items","path":"/items/0"}]""")]
    [InlineData("""[{"op":"add","path":"/missing/0","value":1}]""")]
    [InlineData("""[{"op":"remove","path":""}]""")]
    public void InvalidPreconditionsArePatchConflicts(string patch) =>
        Assert.Throws<DiffPatchConflictException>(() => Diff.ApplyJsonPatch("""{"a":1,"items":[1,2]}""", patch));

    [Theory]
    [InlineData("""[{"op":"replace","path":"a","value":null}]""")]
    [InlineData("""[{"op":"add","path":"/a~2","value":7}]""")]
    [InlineData("""[{"op":"replace","path":"/a"}]""")]
    [InlineData("""[{"op":"unknown","path":""}]""")]
    [InlineData("""[{"op":"add","op":"test","path":"/a","value":7}]""")]
    public void InvalidPatchSyntaxIsRejected(string patch) => Assert.Throws<FormatException>(() => Diff.ApplyJsonPatch("""{"a":1}""", patch));

    [Fact]
    public void PatchCopyGrowthIsBounded()
    {
        var limits = new DiffOptions { MaxInputSize = 140, MaxNodes = 100 };
        var text = new string('x', 60);
        var input = JsonSerializer.Serialize(new { a = text });
        const string patch = """
            [{"op":"copy","from":"/a","path":"/b"},{"op":"copy","from":"/a","path":"/c"}]
            """;
        Assert.Throws<DiffPatchConflictException>(() => Diff.ApplyJsonPatch(input, patch, limits));
    }

    [Fact]
    public void ObjectPatchPreservesOriginalCreatesIndependentValuesAndSupportsUndo()
    {
        var old = new Project("Demo", ["one"], new Dictionary<string, int> { ["age"] = 1 });
        var target = new Project("New", ["one", "two"], new Dictionary<string, int> { ["age"] = 2 });
        var patch = Diff.CreatePatch(old, target);
        Assert.Equal(1, patch.FormatVersion);
        var updated = Diff.Apply(old, patch);
        Assert.True(Diff.AreEqual(target, updated));
        Assert.Equal("Demo", old.Name);
        Assert.NotSame(target.Tags, updated.Tags);
        Assert.True(Diff.AreEqual(old, Diff.Apply(updated, Diff.Reverse(patch))));
        old.Counters["age"] = 3;
        Assert.False(Diff.CanApply(old, patch));
        Assert.Throws<DiffPatchConflictException>(() => Diff.Apply(old, patch));
    }

    [Fact]
    public void ObjectPatchesRejectUnsupportedAndPrivateDataBeforeSerializing()
    {
        var loop = new Node();
        loop.Next = loop;
        Assert.Throws<NotSupportedException>(() => Diff.CreatePatch(loop, loop));
        Assert.Throws<NotSupportedException>(() => Diff.CreatePatch(new PrivateRecord(), new PrivateRecord()));
        Assert.Throws<NotSupportedException>(() => Diff.CreatePatch(new Credentials("one"), new Credentials("two")));
        Assert.Throws<NotSupportedException>(() => Diff.CreatePatch<object>(new Project("one", [], []), new Project("two", [], [])));
    }

    public sealed record Project(string Name, List<string> Tags, Dictionary<string, int> Counters);
    public sealed class Node { public Node? Next { get; set; } }
    public sealed class PrivateRecord { [DiffIgnore] public string Value => throw new InvalidOperationException(); }
    public sealed record Credentials(string Password);
}
