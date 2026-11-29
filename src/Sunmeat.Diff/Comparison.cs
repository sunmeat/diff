using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Sunmeat.Diff;

internal sealed class Comparison(DiffOptions options, ChangeBuffer changes)
{
    private readonly HashSet<ReferencePair> active = new(ReferencePairComparer.Instance);
    private readonly Dictionary<object, object> leftReferences = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, object> rightReferences = new(ReferenceEqualityComparer.Instance);

    public void Compare(object? first, object? second, bool ignoreRootType = false) =>
        CompareNode(first, second, DiffPath.Root, 0, record: true, ignoreType: ignoreRootType);

    private bool CompareNode(object? first, object? second, DiffPath path, int depth, bool record, bool masked = false, bool ignoreType = false)
    {
        if (!changes.Visit(depth))
            return false;
        if (record && !masked && IsRedacted(path, options))
        {
            if (CompareNode(first, second, path, depth, record: false, masked: true, ignoreType: ignoreType))
                return true;
            return Changed(path, DiffChangeKind.Modified, first, second, record, masked: true);
        }

        if (first is null || second is null)
            return first is null && second is null || Changed(path, DiffChangeKind.Modified, first, second, record);

        if (first is XmlInput.MaskedXml leftSecret && second is XmlInput.MaskedXml rightSecret)
            return Scalars.TextEquals(leftSecret.Text, rightSecret.Text, options) ||
                Changed(path, DiffChangeKind.Modified, first, second, record, masked: true);
        if (first is XmlInput.MaskedXml || second is XmlInput.MaskedXml)
            return Changed(path, DiffChangeKind.TypeChanged, first, second, record, masked: true);

        var firstType = first.GetType();
        var secondType = second.GetType();
        if (firstType != secondType && options.CompareRuntimeTypes && !ignoreType)
            return Changed(path, DiffChangeKind.TypeChanged, first, second, record);

        foreach (var comparer in options.Comparers)
        {
            if (comparer.TryCompare(first, second, path) is { } equal)
                return equal || Changed(path, DiffChangeKind.Modified, first, second, record);
        }

        if (Scalars.IsScalar(firstType) || Scalars.IsScalar(secondType))
            return Scalars.Equal(first, second, options) || Changed(path, DiffChangeKind.Modified, first, second, record);
        if (ReferenceEquals(first, second) && !options.CompareReferenceTopology)
            return true;

        var pair = new ReferencePair(first, second);
        var track = !firstType.IsValueType && !secondType.IsValueType;
        if (track && record && options.CompareReferenceTopology &&
            (!Register(leftReferences, first, second) || !Register(rightReferences, second, first)))
            return Changed(path, DiffChangeKind.ReferenceChanged, first, second, record);
        if (track && !active.Add(pair))
            return true;

        try
        {
            var leftMap = MapEntries(first, firstType);
            var rightMap = MapEntries(second, secondType);
            if (leftMap is not null || rightMap is not null)
                return leftMap is not null && rightMap is not null
                    ? Dictionaries(leftMap, rightMap, path, depth, record)
                    : Changed(path, DiffChangeKind.TypeChanged, first, second, record);

            if (first is IEnumerable || second is IEnumerable)
            {
                if (first is not IEnumerable a || second is not IEnumerable b)
                    return Changed(path, DiffChangeKind.TypeChanged, first, second, record);
                return Sequences(a, b, path, depth, record, options.IgnoreCollectionOrder ||
                    IsSet(firstType) && IsSet(secondType));
            }

            if (first is ITuple || second is ITuple)
            {
                if (first is not ITuple a || second is not ITuple b)
                    return Changed(path, DiffChangeKind.TypeChanged, first, second, record);
                return Ordered(Bounded(TupleItems(a)), Bounded(TupleItems(b)), path, depth, record);
            }

            return CompareMembers(first, second, firstType, secondType, path, depth, record);
        }
        finally
        {
            if (track)
                active.Remove(pair);
        }
    }

    private bool CompareMembers(object left, object right, Type firstType, Type secondType, DiffPath path, int depth, bool record)
    {
        var a = Shape.For(firstType);
        var b = firstType == secondType ? a : Shape.For(secondType);
        var equal = true;
        foreach (var name in a.Names.Concat(b.Names).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            if (changes.Stopped)
                return false;
            var child = path.Member(name);
            a.Members.TryGetValue(name, out var before);
            b.Members.TryGetValue(name, out var after);
            if (before?.Ignored == true || after?.Ignored == true || Ignored(child, options))
                continue;
            if (depth == options.MaxDepth)
            {
                changes.FinishEarly(DiffLimit.Depth);
                return false;
            }

            if (!CompareSlot(before?.Read(left), before is not null, after?.Read(right), after is not null, child, depth + 1, record))
            {
                equal = false;
                if (!record)
                    break;
            }
        }
        return equal;
    }

    private bool Dictionaries(IEnumerable<(object Key, object? Value)> first, IEnumerable<(object Key, object? Value)> second,
        DiffPath path, int depth, bool record)
    {
        var comparer = new DictionaryKeyComparer(options.IgnoreDictionaryKeyCase);
        var a = new Dictionary<object, object?>(comparer);
        var b = new Dictionary<object, object?>(comparer);
        Load(first, a);
        if (!changes.Stopped)
            Load(second, b);
        var keys = a.Keys.Concat(b.Keys).Distinct(comparer)
            .Select(key => (Key: key, Label: Scalars.Key(key), Type: key.GetType().FullName))
            .OrderBy(item => item.Label, StringComparer.Ordinal).ThenBy(item => item.Type, StringComparer.Ordinal);
        var equal = true;
        foreach (var key in keys)
        {
            if (changes.Stopped)
                return false;
            var child = path.Append(DiffSegmentKind.Key, key.Label, key.Key is string ? null : key.Type);
            if (Ignored(child, options))
                continue;
            var hasOld = a.TryGetValue(key.Key, out var oldValue);
            var hasNew = b.TryGetValue(key.Key, out var newValue);
            if (!CompareSlot(oldValue, hasOld, newValue, hasNew, child, depth + 1, record))
            {
                equal = false;
                if (!record)
                    break;
            }
        }
        return equal && !changes.Stopped;

        void Load(IEnumerable<(object Key, object? Value)> input, Dictionary<object, object?> output)
        {
            foreach (var item in input)
            {
                if (output.Count == options.MaxCollectionSize)
                {
                    changes.FinishEarly(DiffLimit.Collection);
                    return;
                }
                _ = Scalars.Key(item.Key);
                if (!output.TryAdd(item.Key, item.Value))
                    throw new ArgumentException("A dictionary contains duplicate keys under the configured comparison.");
            }
        }
    }

    private bool Sequences(IEnumerable first, IEnumerable second, DiffPath path, int depth, bool record, bool unordered)
    {
        var a = Bounded(first);
        if (changes.Stopped)
            return false;
        var b = Bounded(second);
        if (changes.Stopped)
            return false;
        return unordered ? Unordered(a, b, path, depth, record) : Ordered(a, b, path, depth, record);
    }

    private bool Ordered(List<object?> first, List<object?> second, DiffPath path, int depth, bool record)
    {
        var equal = true;
        for (var i = 0; i < Math.Max(first.Count, second.Count) && !changes.Stopped; i++)
        {
            var child = path.Index(i);
            if (Ignored(child, options))
                continue;
            if (!CompareSlot(i < first.Count ? first[i] : null, i < first.Count,
                i < second.Count ? second[i] : null, i < second.Count, child, depth + 1, record))
            {
                equal = false;
                if (!record)
                    break;
            }
        }
        return equal && !changes.Stopped;
    }

    private bool Unordered(List<object?> first, List<object?> second, DiffPath path, int depth, bool record)
    {
        var consumed = new bool[second.Count];
        var eligible = Enumerable.Range(0, second.Count).Where(index => !Ignored(path.Index(index), options)).ToArray();
        var useBuckets = options.CompareRuntimeTypes && options.Comparers.IsEmpty &&
            options.AbsoluteNumericTolerance == 0 && options.RelativeNumericTolerance == 0 && options.DateTimeTolerance == TimeSpan.Zero &&
            !options.IgnoreWhitespace && first.Concat(second).All(item => item is null || Scalars.IsScalar(item.GetType()));
        var bucketComparer = new ScalarKeyComparer(options.IgnoreCase);
        var buckets = useBuckets ? eligible.GroupBy(index => new ScalarKey(second[index]), bucketComparer)
            .ToDictionary(group => group.Key, group => new Queue<int>(group), bucketComparer) : null;
        var remaining = buckets is null ? new LinkedList<int>(eligible) : null;
        var equal = true;
        for (var i = 0; i < first.Count && !changes.Stopped; i++)
        {
            var child = path.Index(i);
            if (Ignored(child, options))
                continue;
            var match = -1;
            if (buckets is not null)
            {
                var key = new ScalarKey(first[i]);
                if (buckets.TryGetValue(key, out var candidates) && candidates.TryDequeue(out var position))
                    match = position;
            }
            else
            {
                for (var candidate = remaining!.First; candidate is not null; candidate = candidate.Next)
                {
                    if (changes.Stopped)
                        return false;
                    if (CompareNode(first[i], second[candidate.Value], child, depth + 1, record: false))
                    {
                        match = candidate.Value;
                        remaining.Remove(candidate);
                        break;
                    }
                }
            }

            if (match >= 0)
            {
                consumed[match] = true;
                if (record && options.CompareReferenceTopology)
                    equal &= CompareNode(first[i], second[match], child, depth + 1, record);
            }
            else
            {
                equal = false;
                if (!record)
                    return false;
                AddSlot(child, DiffChangeKind.Removed, first[i], true, null, false);
            }
        }

        foreach (var index in eligible)
        {
            if (changes.Stopped)
                break;
            if (consumed[index])
                continue;
            equal = false;
            if (!record)
                return false;
            AddSlot(path.Index(index), DiffChangeKind.Added, null, false, second[index], true);
        }
        return equal && !changes.Stopped;
    }

    public void Keyed<T, TKey>(IEnumerable<T> first, IEnumerable<T> second, Func<T, TKey> keySelector, IEqualityComparer<TKey>? comparer)
        where TKey : notnull
    {
        var a = Load(first);
        if (changes.Stopped)
            return;
        var b = Load(second);
        foreach (var key in a.Keys.Concat(b.Keys).Distinct(a.Comparer).OrderBy(key => Scalars.Key(key), StringComparer.Ordinal)
            .ThenBy(key => key.GetType().FullName, StringComparer.Ordinal))
        {
            if (changes.Stopped)
                return;
            var path = DiffPath.Root.Append(DiffSegmentKind.Identity, Scalars.Key(key), typeof(TKey) == typeof(object) ? key.GetType().FullName : null);
            if (Ignored(path, options))
                continue;
            var hasOld = a.TryGetValue(key, out var previous);
            var hasNew = b.TryGetValue(key, out var current);
            if (hasOld && hasNew && previous.Index != current.Index && !options.IgnoreCollectionOrder)
                changes.Add(new DiffChange(path, DiffChangeKind.Moved,
                    Snapshot(previous.Value, true, IsRedacted(path, options)), Snapshot(current.Value, true, IsRedacted(path, options)),
                    DiffPath.Root.Index(previous.Index), DiffPath.Root.Index(current.Index)));
            CompareSlot(hasOld ? previous.Value : null, hasOld, hasNew ? current.Value : null, hasNew, path, 1, record: true);
        }

        Dictionary<TKey, (T Value, int Index)> Load(IEnumerable<T> input)
        {
            var output = new Dictionary<TKey, (T Value, int Index)>(comparer);
            foreach (var item in input)
            {
                if (output.Count == options.MaxCollectionSize)
                {
                    changes.FinishEarly(DiffLimit.Collection);
                    break;
                }
                var key = keySelector(item);
                _ = Scalars.Key(key);
                if (!output.TryAdd(key, (item, output.Count)))
                    throw new ArgumentException("A key selector returned duplicate identities.");
            }
            return output;
        }
    }

    private bool CompareSlot(object? first, bool hasOld, object? second, bool hasNew, DiffPath path, int depth, bool record)
    {
        if (hasOld && hasNew)
            return CompareNode(first, second, path, depth, record);
        if (!changes.Visit(depth))
            return false;
        if (record)
            AddSlot(path, hasOld ? DiffChangeKind.Removed : DiffChangeKind.Added, first, hasOld, second, hasNew);
        return false;
    }

    private bool Changed(DiffPath path, DiffChangeKind kind, object? first, object? second, bool record, bool masked = false)
    {
        if (record)
            AddSlot(path, kind, first, true, second, true, masked);
        return false;
    }

    private void AddSlot(DiffPath path, DiffChangeKind kind, object? first, bool hasOld, object? second, bool hasNew, bool masked = false)
    {
        var redacted = masked || IsRedacted(path, options);
        changes.Add(new DiffChange(path, kind, Snapshot(first, hasOld, redacted), Snapshot(second, hasNew, redacted)));
    }

    internal static bool Ignored(DiffPath path, DiffOptions options)
    {
        var last = path.Segments[^1];
        return last.Kind != DiffSegmentKind.Index && options.IgnoredMembers.Contains(last.Value, StringComparer.Ordinal) ||
            !options.IgnoredPaths.IsEmpty && options.IgnoredPaths.Contains(path.ToString(), StringComparer.Ordinal) ||
            options.IncludeMember?.Invoke(path) == false;
    }

    internal static bool IsRedacted(DiffPath path, DiffOptions options) =>
        path.Segments.Any(segment => IsSensitiveName(segment.Value, options)) || options.RedactPath?.Invoke(path) == true;

    internal static bool IsSensitiveName(string name, DiffOptions? options = null) =>
        name.Equals("Password", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("AccessToken", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("RefreshToken", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("ApiKey", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Secret", StringComparison.OrdinalIgnoreCase) ||
        options?.RedactedMembers.Contains(name, StringComparer.OrdinalIgnoreCase) == true;

    private DiffValue Snapshot(object? value, bool present, bool redacted) => !present ? DiffValue.Missing :
        redacted ? DiffValue.Redacted : value is null ? DiffValue.Null :
        DiffValue.Display(changes.Bound(Scalars.Display(value)));

    private List<object?> Bounded(IEnumerable values)
    {
        var result = new List<object?>();
        if (changes.Stopped)
            return result;
        foreach (var value in values)
        {
            if (result.Count == options.MaxCollectionSize)
            {
                changes.FinishEarly(DiffLimit.Collection);
                break;
            }
            result.Add(value);
        }
        return result;
    }

    private static bool Register(Dictionary<object, object> map, object key, object value)
    {
        if (map.TryGetValue(key, out var previous))
            return ReferenceEquals(previous, value);
        map.Add(key, value);
        return true;
    }

    private static bool IsSet(Type type) => type.GetInterfaces().Any(item =>
        item.IsGenericType && (item.GetGenericTypeDefinition() == typeof(ISet<>) || item.GetGenericTypeDefinition() == typeof(IReadOnlySet<>)));

    private static IEnumerable<object?> TupleItems(ITuple value)
    {
        for (var i = 0; i < value.Length; i++)
            yield return value[i];
    }

    private static IEnumerable<(object Key, object? Value)>? MapEntries(object value, Type type)
    {
        if (value is IDictionary map)
            return NonGenericEntries(map);
        return type.GetInterfaces().Any(item => item.IsGenericType &&
            (item.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>) || item.GetGenericTypeDefinition() == typeof(IDictionary<,>)))
            ? GenericEntries((IEnumerable)value) : null;
    }

    private static IEnumerable<(object, object?)> NonGenericEntries(IDictionary entries)
    {
        foreach (DictionaryEntry entry in entries)
            yield return (entry.Key, entry.Value);
    }

    private static IEnumerable<(object, object?)> GenericEntries(IEnumerable entries)
    {
        foreach (var entry in entries)
        {
            var shape = Shape.For(entry!.GetType());
            yield return (shape.Members["Key"].Read(entry)!, shape.Members["Value"].Read(entry));
        }
    }

    private readonly record struct ScalarKey(object? Value);
    private sealed class ScalarKeyComparer(bool ignoreCase) : IEqualityComparer<ScalarKey>
    {
        public bool Equals(ScalarKey x, ScalarKey y) => ignoreCase && x.Value is string a && y.Value is string b
            ? StringComparer.OrdinalIgnoreCase.Equals(a, b) : object.Equals(x.Value, y.Value);
        public int GetHashCode(ScalarKey key) => ignoreCase && key.Value is string text
            ? StringComparer.OrdinalIgnoreCase.GetHashCode(text) : key.Value?.GetHashCode() ?? 0;
    }

    private readonly record struct ReferencePair(object Left, object Right);

    private sealed class ReferencePairComparer : IEqualityComparer<ReferencePair>
    {
        public static ReferencePairComparer Instance { get; } = new();
        public bool Equals(ReferencePair x, ReferencePair y) => ReferenceEquals(x.Left, y.Left) && ReferenceEquals(x.Right, y.Right);
        public int GetHashCode(ReferencePair pair) => HashCode.Combine(RuntimeHelpers.GetHashCode(pair.Left), RuntimeHelpers.GetHashCode(pair.Right));
    }

    private sealed class DictionaryKeyComparer(bool ignoreCase) : IEqualityComparer<object>
    {
        public new bool Equals(object? first, object? second) => ignoreCase && first is string a && second is string b
            ? StringComparer.OrdinalIgnoreCase.Equals(a, b) : object.Equals(first, second);

        public int GetHashCode(object key) => ignoreCase && key is string value
            ? StringComparer.OrdinalIgnoreCase.GetHashCode(value) : key.GetHashCode();
    }
}

internal sealed class Shape
{
    private static readonly ConditionalWeakTable<Type, Shape> Cache = new();

    private Shape(Type type)
    {
        Members = new Dictionary<string, Member>(StringComparer.Ordinal);
        for (var current = type; current is not null; current = current.BaseType)
        {
            foreach (var info in current.GetMembers(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                var allowed = info is FieldInfo field && !typeof(Delegate).IsAssignableFrom(field.FieldType) ||
                    info is PropertyInfo { GetMethod.IsPublic: true } property && property.GetIndexParameters().Length == 0 &&
                    !typeof(Delegate).IsAssignableFrom(property.PropertyType);
                if (allowed)
                    Members.TryAdd(info.Name, new Member(info));
            }
        }
        Names = Members.Keys.Order(StringComparer.Ordinal).ToArray();
    }

    public Dictionary<string, Member> Members { get; }
    public string[] Names { get; }
    public static Shape For(Type type) => Cache.GetValue(type, static key => new Shape(key));

    internal sealed class Member(MemberInfo info)
    {
        public MemberInfo Info => info;
        public bool Ignored { get; } = Attribute.IsDefined(info, typeof(DiffIgnoreAttribute), inherit: true);
        public Type ValueType => info is FieldInfo field ? field.FieldType : ((PropertyInfo)info).PropertyType;

        public object? Read(object instance)
        {
            try { return info is FieldInfo field ? field.GetValue(instance) : ((PropertyInfo)info).GetValue(instance); }
            catch (TargetInvocationException)
            {
                throw new InvalidOperationException("A public getter threw while reading the comparison model.");
            }
        }
    }
}
