using System.Linq.Expressions;

namespace Sunmeat.Diff;

/// <summary>Compares objects, texts, structured documents, files and directories.</summary>
public static partial class Diff
{
    /// <summary>Compares two values using their public structure.</summary>
    public static DiffResult Compare<T>(T first, T second, DiffOptions? options = null) => CompareObjects(first, second, options);

    /// <summary>Returns whether both values are equal under the configured policy.</summary>
    public static bool AreEqual<T>(T first, T second, DiffOptions? options = null) =>
        CompareObjects(first, second, Settings(options) with { StopAfterFirstDifference = true }).AreEqual;

    /// <summary>Compares object members, dictionary keys and sequence items.</summary>
    public static DiffResult CompareObjects(object? first, object? second, DiffOptions? options = null)
    {
        var settings = Settings(options);
        var changes = new ChangeBuffer(settings);
        new Comparison(settings, changes).Compare(first, second);
        return changes.ToResult();
    }

    /// <summary>Compares two finite sequences with the configured sequence policy.</summary>
    public static DiffResult CompareCollections<T>(IEnumerable<T> first, IEnumerable<T> second, DiffOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var settings = Settings(options);
        var changes = new ChangeBuffer(settings);
        new Comparison(settings, changes).Compare(first, second, ignoreRootType: true);
        return changes.ToResult();
    }

    /// <summary>Pairs items by their unique scalar or tuple identity, then compares members and positions.</summary>
    public static DiffResult CompareCollections<T, TKey>(IEnumerable<T> first, IEnumerable<T> second, Func<T, TKey> keySelector,
        DiffOptions? options = null, IEqualityComparer<TKey>? keyComparer = null) where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(keySelector);
        var settings = Settings(options);
        var changes = new ChangeBuffer(settings);
        new Comparison(settings, changes).Keyed(first, second, keySelector, keyComparer);
        return changes.ToResult();
    }

    /// <summary>Creates a reusable comparer using explicit settings.</summary>
    public static DiffEngine Configure(DiffOptions options) => new(Settings(options));

    /// <summary>Begins a one-off comparison using expression-based path exclusions.</summary>
    public static DiffBuilder<T> Between<T>(T first, T second) => new(first, second, new DiffOptions());

    internal static DiffOptions Settings(DiffOptions? options) => (options ?? Defaults).Validated();
    internal static DiffOptions Defaults { get; } = new();
}

/// <summary>Reusable comparison settings. User callbacks must be safe for concurrent calls when shared.</summary>
public sealed class DiffEngine
{
    private readonly DiffOptions options;
    internal DiffEngine(DiffOptions options) => this.options = options;

    /// <summary>Compares two objects using the saved policy.</summary>
    public DiffResult Compare<T>(T first, T second) => Diff.Compare(first, second, options);

    /// <summary>Checks if two objects are equal using the saved policy.</summary>
    public bool AreEqual<T>(T first, T second) => Diff.AreEqual(first, second, options);
}

/// <summary>Immutable configuration for a comparison between two specific values.</summary>
public sealed class DiffBuilder<T>
{
    private readonly T first;
    private readonly T second;
    private readonly DiffOptions options;

    internal DiffBuilder(T first, T second, DiffOptions options) => (this.first, this.second, this.options) = (first, second, options);

    /// <summary>Excludes one public member path from the comparison.</summary>
    public DiffBuilder<T> Ignore<TMember>(Expression<Func<T, TMember>> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        var members = new Stack<string>();
        Expression? expression = selector.Body;
        if (expression is UnaryExpression { NodeType: ExpressionType.Convert } conversion)
            expression = conversion.Operand;
        while (expression is MemberExpression member)
        {
            members.Push(member.Member.Name);
            expression = member.Expression;
        }
        if (members.Count == 0 || expression != selector.Parameters[0])
            throw new ArgumentException("Select a field or property path rooted in the model.", nameof(selector));

        var path = members.Aggregate(DiffPath.Root, (current, member) => current.Member(member));
        return new DiffBuilder<T>(first, second, options with { IgnoredPaths = options.IgnoredPaths.Add(path.ToString()) });
    }

    /// <summary>Excludes all members with the supplied name.</summary>
    public DiffBuilder<T> IgnoreMember(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return new DiffBuilder<T>(first, second, options with { IgnoredMembers = options.IgnoredMembers.Add(name) });
    }

    /// <summary>Uses ordinal case-insensitive string equality.</summary>
    public DiffBuilder<T> IgnoreCase() => new(first, second, options with { IgnoreCase = true });

    /// <summary>Compares collections as multisets.</summary>
    public DiffBuilder<T> IgnoreCollectionOrder() => new(first, second, options with { IgnoreCollectionOrder = true });

    /// <summary>Runs the comparison.</summary>
    public DiffResult Compare() => Diff.Compare(first, second, options);
}
