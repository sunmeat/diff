using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Sunmeat.Diff.Tests;

public sealed class ObjectTests
{
    [Fact]
    public void DeepComparisonIncludesFieldsAndNestedRecordMembers()
    {
        var a = new Person { Code = 13, Home = new Address("Kyiv") };
        var b = new Person { Code = 15, Home = new Address("Lviv") };
        var result = Diff.Compare(a, b);
        Assert.False(result.AreEqual);
        Assert.Equal(["Code", "Home.City"], result.Changes.Select(change => change.Path.ToString()));
        Assert.Equal(2, result.ModifiedCount);
        a.Code = 44;
        Assert.Equal("13", result.Changes[0].OldValue.Text);
    }

    [Fact]
    public void ComparingDifferentShapesDistinguishesAnAbsentMemberFromNull()
    {
        var result = Diff.CompareObjects(new { Name = "Example" }, new { Name = "Example", Name2 = (string?)null },
            new DiffOptions { CompareRuntimeTypes = false });
        var change = Assert.Single(result.Changes);
        Assert.Equal(DiffChangeKind.Added, change.Kind);
        Assert.False(change.OldValue.IsPresent);
        Assert.True(change.NewValue.IsPresent);
        Assert.True(change.NewValue.IsNull);
    }

    [Fact]
    public void DefaultReflectionSkipsDelegatesIndexersStaticMembersAndIgnoredMembers()
    {
        var a = new Person { Ignored = "before", Callback = () => throw new InvalidOperationException() };
        var b = new Person { Ignored = "after", Callback = () => throw new InvalidOperationException() };
        Assert.True(Diff.AreEqual(a, b));
    }

    [Fact]
    public void FluentIgnoreOnlyExcludesTheSelectedNestedMemberPath()
    {
        var before = new { Home = new Address("Kyiv"), Work = new Address("Kyiv"), Name = "OLE" };
        var after = new { Home = new Address("Lviv"), Work = new Address("Lviv"), Name = "ole" };
        var result = Diff.Between(before, after).Ignore(x => x.Home.City).IgnoreCase().Compare();
        Assert.Equal("Work.City", Assert.Single(result.Changes).Path.ToString());
        Assert.Throws<ArgumentException>(() => Diff.Between(before, after).Ignore(x => x.Name.ToLowerInvariant()));
    }

    [Fact]
    public void GetterFailuresAreReportedWithoutRetainingTheirMessages()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Diff.Compare(new BadGetter(), new BadGetter()));
        Assert.Null(error.InnerException);
        Assert.DoesNotContain("example-token", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void NumericEqualityPreservesWidthsAndUsesExplicitTolerance()
    {
        Assert.False(Diff.AreEqual(BigInteger.Pow(2, 100), BigInteger.Pow(2, 100) + 1));
        Assert.False(Diff.AreEqual(Int128.MaxValue, Int128.MaxValue - 1));
        Assert.False(Diff.AreEqual(9007199254740993L, 9007199254740992L));
        Assert.False(Diff.AreEqual(1.001m, 1m));
        Assert.True(Diff.AreEqual(1.001m, 1m, new DiffOptions { AbsoluteNumericTolerance = .002 }));
        Assert.True(Diff.AreEqual(2_000_000.0, 2_000_001.0, new DiffOptions { RelativeNumericTolerance = 1e-6 }));
        Assert.False(Diff.AreEqual(ulong.MaxValue, ulong.MaxValue - 1, new DiffOptions { AbsoluteNumericTolerance = .01 }));
        Assert.True(Diff.AreEqual(double.NaN, double.NaN));
        Assert.True(Diff.AreEqual(-0.0, 0.0));
        Assert.False(Diff.AreEqual(double.NegativeInfinity, double.PositiveInfinity));
        Assert.False(Diff.AreEqual(Half.PositiveInfinity, (Half)100));
        Assert.True(Diff.CompareObjects(1, 1m, new DiffOptions { CompareRuntimeTypes = false }).AreEqual);
        Assert.Equal(DiffChangeKind.TypeChanged, Assert.Single(Diff.CompareObjects(1, 1L).Changes).Kind);
    }

    [Fact]
    public void TemporalToleranceUsesUtcForOffsetsAndTicksForDurations()
    {
        var now = new DateTimeOffset(2026, 4, 12, 11, 0, 0, TimeSpan.Zero);
        var settings = new DiffOptions { DateTimeTolerance = TimeSpan.FromSeconds(1) };
        Assert.True(Diff.AreEqual(now, now.ToOffset(TimeSpan.FromHours(3))));
        Assert.True(Diff.AreEqual(now, now.AddMilliseconds(750), settings));
        Assert.False(Diff.AreEqual(now, now.AddSeconds(2), settings));
        Assert.False(Diff.AreEqual(TimeSpan.MinValue, TimeSpan.MaxValue, settings));
        Assert.True(Diff.AreEqual(new DateOnly(2026, 4, 12), new DateOnly(2026, 4, 13),
            settings with { DateTimeTolerance = TimeSpan.FromDays(1) }));
    }

    [Fact]
    public void RecursionTracksPairedReferencesAndCanCheckAliasing()
    {
        var a = new Link("Loop");
        var b = new Link("Loop");
        a.Next = a;
        b.Next = b;
        Assert.True(Diff.AreEqual(a, b));
        b.Name = "New";
        Assert.Equal("Name", Assert.Single(Diff.Compare(a, b).Changes).Path.ToString());

        var shared = new Link("leaf");
        var first = new[] { shared, shared };
        var second = new[] { new Link("leaf"), new Link("leaf") };
        Assert.True(Diff.AreEqual(first, second));
        Assert.Equal(DiffChangeKind.ReferenceChanged,
            Assert.Single(Diff.Compare(first, second, new DiffOptions { CompareReferenceTopology = true }).Changes).Kind);
    }

    [Fact]
    public void UnorderedComparisonRetainsMultiplicityAndIgnoresSetEnumerationOrder()
    {
        var settings = new DiffOptions { IgnoreCollectionOrder = true, IgnoreCase = true };
        Assert.True(Diff.CompareCollections(new[] { "a", "a", "B" }, new[] { "b", "A", "a" }, settings).AreEqual);
        Assert.False(Diff.CompareCollections(new[] { "a", "a", "B" }, new[] { "b", "B", "a" }, settings).AreEqual);
        Assert.True(Diff.CompareCollections(new[] { new Address("Lviv"), new Address("Kyiv") },
            new[] { new Address("KYIV"), new Address("LVIV") }, settings).AreEqual);
        Assert.True(Diff.AreEqual(new HashSet<int> { 3, 7 }, new HashSet<int> { 7, 3 }));
        Assert.True(Diff.AreEqual((5, "one"), (5, "one")));
        Assert.False(Diff.AreEqual((5, "one"), (5, "two")));
    }

    [Fact]
    public void KeyedCollectionsUseStablePathsAndRejectDuplicateIdentities()
    {
        var a = new[] { new Customer(1, "US", "Ada"), new Customer(2, "UA", "Olena") };
        var b = new[] { new Customer(2, "UA", "Oлена"), new Customer(1, "US", "Ada") };
        var result = Diff.CompareCollections(a, b, item => (item.Id, item.Region));
        Assert.Equal(2, result.MovedCount);
        var change = Assert.Single(result.Changes.Where(change => change.Kind == DiffChangeKind.Modified));
        Assert.Equal(DiffSegmentKind.Identity, change.Path.Segments[0].Kind);
        Assert.Equal("Name", change.Path.Segments[1].Value);
        Assert.Throws<InvalidOperationException>(change.Path.ToJsonPointer);
        Assert.Throws<ArgumentException>(() => Diff.CompareCollections(a, new[] { b[0], b[0] }, item => item.Id));
    }

    [Fact]
    public void DictionariesHaveDeterministicTypedKeysAndCasePolicy()
    {
        var left = ImmutableDictionary<string, int>.Empty.Add("a.~/b", 1).Add("Theme", 2);
        var right = ImmutableDictionary<string, int>.Empty.Add("theme", 2).Add("a.~/b", 4);
        var result = Diff.Compare(left, right, new DiffOptions { IgnoreDictionaryKeyCase = true });
        var change = Assert.Single(result.Changes);
        Assert.Equal(DiffSegmentKind.Key, change.Path.Segments[0].Kind);
        Assert.Equal("/a.~0~1b", change.Path.ToJsonPointer());
        Assert.Contains("a.~/b", change.Path.ToString(), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => Diff.Compare(
            new Dictionary<string, int> { ["A"] = 1, ["a"] = 2 },
            new Dictionary<string, int>(), new DiffOptions { IgnoreDictionaryKeyCase = true }));
    }

    [Fact]
    public void LimitsNeverReportAnIncompleteResultAsEqual()
    {
        var finite = Diff.CompareCollections(CountingSequence(), CountingSequence(), new DiffOptions { MaxCollectionSize = 12 });
        Assert.Equal(DiffLimit.Collection, finite.Limit);
        Assert.False(finite.AreEqual);
        var a = new Link("a") { Next = new Link("b") { Next = new Link("c") } };
        var b = new Link("a") { Next = new Link("b") { Next = new Link("c") } };
        Assert.Equal(DiffLimit.Depth, Diff.Compare(a, b, new DiffOptions { MaxDepth = 1 }).Limit);
        Assert.Equal(DiffLimit.Work, Diff.Compare(a, b, new DiffOptions { MaxNodes = 1 }).Limit);
        var changes = Diff.Compare(new[] { 1, 2 }, new[] { 3, 4 }, new DiffOptions { MaxChanges = 1 });
        Assert.Equal(DiffLimit.Changes, changes.Limit);
        Assert.Equal(DiffLimit.FirstDifference, Diff.Compare(1, 2, new DiffOptions { StopAfterFirstDifference = true }).Limit);
        Assert.Throws<ArgumentException>(() => Diff.Compare(1, 1, new DiffOptions { MaxNodes = 0 }));
    }

    [Fact]
    public async Task ReusableComparersMayBeSharedByConcurrentCallers()
    {
        var settings = new DiffOptions { Comparers = [new VersionComparer()] };
        var engine = Diff.Configure(settings);
        var work = Enumerable.Range(0, 32)
            .Select(index => Task.Run(() => engine.AreEqual(new Version(1, 0), new Version(index % 2, 1))));
        Assert.Equal(16, (await Task.WhenAll(work)).Count(equal => equal));
    }

    [Fact]
    public void ReportsDistinguishRedactionNullAndPrivateSubtrees()
    {
        var old = new { Password = "pass-example-one", Token = new { HiddenKey = "one" }, Name = "old" };
        var current = new { Password = "pass-example-two", Token = new { HiddenKey = "two" }, Name = "<script> & example\u001b[31m" };
        var result = Diff.Compare(old, current, new DiffOptions
        {
            Culture = CultureInfo.GetCultureInfo("uk-UA"),
            RedactedMembers = ["Token"]
        });
        Assert.Equal(2, result.Changes.Count(change => change.NewValue.IsRedacted));
        Assert.DoesNotContain("HiddenKey", result.ToJson(), StringComparison.Ordinal);
        foreach (var report in new[] { result.ToText(), result.ToMarkdown(), result.ToJson(), result.ToHtml(), result.ToCsv() })
            Assert.DoesNotContain("pass-example", report, StringComparison.Ordinal);
        Assert.Contains("Порівняння завершено", result.ToText(), StringComparison.Ordinal);
        Assert.Contains("lang=\"uk\"", result.ToHtml(), StringComparison.Ordinal);
        Assert.DoesNotContain("<script> & example", result.ToHtml(), StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", result.ToHtml(), StringComparison.Ordinal);
        Assert.DoesNotContain("\u001b", result.ToText(), StringComparison.Ordinal);
        Assert.Contains("\"kind\":\"Member\"", result.ToJson(), StringComparison.Ordinal);
        Assert.Contains("'=1+1", Diff.Compare("old", "=1+1").ToCsv(), StringComparison.Ordinal);
        using var json = JsonDocument.Parse(result.ToJson());
        Assert.Equal(3, json.RootElement.GetProperty("changeCount").GetInt32());
    }

    private static IEnumerable<int> CountingSequence()
    {
        for (var i = 0; ; i++)
            yield return i;
    }

    private sealed class Person
    {
        public int Code;
        public Address? Home { get; init; }
        [DiffIgnore] public string Ignored { get; init; } = "";
        public Func<int>? Callback { get; init; }
        public int this[int index] => throw new InvalidOperationException();
    }

    private sealed record Address(string City);
    private sealed record Customer(int Id, string Region, string Name);

    private sealed class Link(string name)
    {
        public string Name { get; set; } = name;
        public Link? Next { get; set; }
    }

    private sealed class BadGetter
    {
        public string Value => throw new InvalidOperationException("example-token");
    }

    private sealed class VersionComparer : IDiffComparer
    {
        public bool? TryCompare(object first, object second, DiffPath path) =>
            first is Version a && second is Version b ? a.Major == b.Major : null;
    }
}
