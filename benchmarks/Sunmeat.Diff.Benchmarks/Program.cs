using System.Text.Json;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using DeepEqual.Syntax;
using DiffPlex;
using KellermanSoftware.CompareNetObjects;
using Sunmeat.Diff;

BenchmarkSwitcher.FromAssembly(typeof(EqualityBenchmarks).Assembly).Run(args);

[MemoryDiagnoser]
public class EqualityBenchmarks
{
    [Params(false, true)] public bool Equal { get; set; }

    private Person before = null!;
    private Person after = null!;
    private readonly CompareLogic compareNetObjects = new();
    private readonly ObjectsComparer.Comparer<Person> objectsComparer = new();

    [GlobalSetup]
    public void Prepare()
    {
        before = new Person("Olena", new Address("Kyiv", "01001"));
        after = new Person("Olena", new Address(Equal ? "Kyiv" : "Lviv", "01001"));
    }

    [Benchmark(Baseline = true)]
    public bool Manual() =>
        before.Name == after.Name && before.Home.City == after.Home.City && before.Home.PostalCode == after.Home.PostalCode;

    [Benchmark] public bool DotNetRecordEquality() => before.Equals(after);
    [Benchmark] public bool Sunmeat() => Diff.AreEqual(before, after);
    [Benchmark] public bool CompareNetObjects() => compareNetObjects.Compare(before, after).AreEqual;
    [Benchmark] public bool DeepEqual() => before.IsDeepEqual(after);
    [Benchmark] public bool ObjectsComparer() => objectsComparer.Compare(before, after);

    public sealed record Address(string City, string PostalCode);
    public sealed record Person(string Name, Address Home);
}

[MemoryDiagnoser]
public class TextEqualityBenchmarks
{
    private readonly string oldText = string.Join('\n', Enumerable.Range(0, 600).Select(i => $"Record {i}"));
    private readonly string newText = string.Join('\n', Enumerable.Range(0, 600).Select(i => i == 300 ? "Updated record" : $"Record {i}"));
    private readonly TextDiffOptions options = new() { Comparison = new DiffOptions { StopAfterFirstDifference = true } };

    [Benchmark(Baseline = true)] public bool OrdinalStringEquality() => string.Equals(oldText, newText, StringComparison.Ordinal);
    [Benchmark] public bool SunmeatLineResult() => Diff.CompareText(oldText, newText, options).AreEqual;
    [Benchmark] public bool DiffPlexLineResult() => Differ.Instance.CreateLineDiffs(oldText, newText, false, false).DiffBlocks.Count == 0;
}

[MemoryDiagnoser]
public class JsonEqualityBenchmarks
{
    private readonly JsonDiffPatchDotNet.JsonDiffPatch jsonDiffPatch = new();
    private readonly string source = JsonSerializer.Serialize(Enumerable.Range(0, 200).Select(i => new { key = i, label = "item" }));
    private readonly string target = JsonSerializer.Serialize(Enumerable.Range(0, 200).Select(i => new { key = i, label = i == 100 ? "updated" : "item" }));
    private readonly DiffOptions options = new() { StopAfterFirstDifference = true };

    [Benchmark(Baseline = true)] public bool Sunmeat() => Diff.CompareJson(source, target, options).AreEqual;
    [Benchmark] public bool JsonDiffPatch() => jsonDiffPatch.Diff(source, target) is null;
}

[MemoryDiagnoser]
public class WorkloadBenchmarks
{
    private Item[] before = null!;
    private Item[] after = null!;
    private string oldJson = null!;
    private string newJson = null!;
    private byte[] oldBytes = null!;
    private byte[] newBytes = null!;
    private string patch = null!;

    [Params(100, 10_000, 100_000)] public int Count { get; set; }

    [GlobalSetup]
    public void Prepare()
    {
        before = Enumerable.Range(0, Count).Select(i => new Item(i, "record")).ToArray();
        after = before.ToArray();
        after[Count / 2] = new Item(Count / 2, "changed");
        oldJson = JsonSerializer.Serialize(before.Take(Math.Min(1_000, Count)));
        var jsonItems = after.Take(Math.Min(1_000, Count)).ToArray();
        jsonItems[^1] = jsonItems[^1] with { Text = "changed" };
        newJson = JsonSerializer.Serialize(jsonItems);
        patch = Diff.CreateJsonPatch(oldJson, newJson);
        oldBytes = new byte[Count * 16];
        newBytes = new byte[oldBytes.Length];
        newBytes[Count] = 2;
    }

    [Benchmark] public int Positional() => Diff.CompareCollections(before, after).ChangeCount;
    [Benchmark] public int Keyed() => Diff.CompareCollections(before, after, x => x.Id).ChangeCount;
    [Benchmark] public int JsonStructure() => Diff.CompareJson(oldJson, newJson).ChangeCount;
    [Benchmark] public int BinaryRanges() => Diff.CompareBinary(oldBytes, newBytes).ChangeCount;
    [Benchmark] public string GeneratePatch() => Diff.CreateJsonPatch(oldJson, newJson);
    [Benchmark] public string ApplyPatch() => Diff.ApplyJsonPatch(oldJson, patch);

    public sealed record Item(int Id, string Text);
}

[MemoryDiagnoser]
public class ColdStartBenchmarks
{
    [Benchmark]
    public bool FirstDeepComparison() => Diff.AreEqual(new Entry("one", new Entry("two", null)),
        new Entry("one", new Entry("two", null)));
    private sealed record Entry(string Text, Entry? Next);
}
