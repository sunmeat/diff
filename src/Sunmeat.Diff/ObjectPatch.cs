using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Sunmeat.Diff;

/// <summary>An independent, reversible patch for a supported JSON-compatible CLR model.</summary>
public sealed class ObjectPatch<T>
{
    internal string Before { get; }
    internal string After { get; }

    internal ObjectPatch(string before, string after)
    {
        Before = before;
        After = after;
        JsonOperations = JsonPatch.Create(before, after, Diff.Defaults);
    }

    /// <summary>Patch schema version.</summary>
    public int FormatVersion => 1;

    /// <summary>Ordered RFC 6902 operations for the model's JSON representation. Treat their values as application data.</summary>
    public string JsonOperations { get; }
}

public static partial class Diff
{
    /// <summary>Creates a strict reversible patch for an acyclic model whose public state round-trips through System.Text.Json.</summary>
    public static ObjectPatch<T> CreatePatch<T>(T source, T target) =>
        new(ObjectSnapshot.Capture(source), ObjectSnapshot.Capture(target));

    /// <summary>Verifies the expected source and returns a new object. The original stays untouched.</summary>
    public static T Apply<T>(T source, ObjectPatch<T> patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        if (!CanApply(source, patch))
            throw new DiffPatchConflictException("The source model differs from the expected snapshot.");
        return ObjectSnapshot.Read<T>(ApplyJsonPatch(patch.Before, patch.JsonOperations));
    }

    /// <summary>Tests whether the model still matches the patch's expected source.</summary>
    public static bool CanApply<T>(T source, ObjectPatch<T> patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        return JsonPatch.Equivalent(ObjectSnapshot.Capture(source), patch.Before, Defaults);
    }

    /// <summary>Builds an inverse that requires the original patch's target snapshot.</summary>
    public static ObjectPatch<T> Reverse<T>(ObjectPatch<T> patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        return new ObjectPatch<T>(patch.After, patch.Before);
    }
}

internal static class ObjectSnapshot
{
    private static readonly JsonSerializerOptions Serializer = new()
    {
        IncludeFields = true,
        MaxDepth = 64,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver()
    };

    public static string Capture<T>(T source)
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var budget = new SnapshotBudget();
        Check(source, typeof(T), 0, seen, budget);
        try
        {
            var snapshot = JsonSerializer.Serialize(source, Serializer);
            if (snapshot.Length > Diff.Defaults.MaxInputSize)
                throw Unsupported();
            var roundTrip = Read<T>(snapshot);
            if (!Diff.AreEqual(source, roundTrip, Diff.Defaults with { MaxChanges = 1, CompareReferenceTopology = true }))
                throw Unsupported();
            return snapshot;
        }
        catch (JsonException) { throw Unsupported(); }
        catch (NotSupportedException) { throw Unsupported(); }
    }

    public static T Read<T>(string snapshot)
    {
        try { return JsonSerializer.Deserialize<T>(snapshot, Serializer)!; }
        catch (JsonException) { throw Unsupported(); }
        catch (NotSupportedException) { throw Unsupported(); }
    }

    private static void Check(object? value, Type declaredType, int depth, HashSet<object> seen, SnapshotBudget budget)
    {
        budget.Visit(depth);
        if (value is null)
            return;
        var type = Nullable.GetUnderlyingType(declaredType) ?? declaredType;
        if (value.GetType() != type)
            throw Unsupported();
        if (value is string text)
            budget.Size(text.Length);
        if (Scalars.IsScalar(type))
            return;
        if (!type.IsValueType && !seen.Add(value))
            throw Unsupported();

        if (type.IsArray && type.GetArrayRank() == 1)
        {
            Items((ICollection)value, type.GetElementType()!, depth, seen, budget);
            return;
        }
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
        {
            Items((ICollection)value, type.GetGenericArguments()[0], depth, seen, budget);
            return;
        }
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Dictionary<,>) &&
            type.GetGenericArguments()[0] == typeof(string))
        {
            var dictionary = (IDictionary)value;
            if (dictionary.Count > Diff.Defaults.MaxCollectionSize)
                throw Unsupported();
            foreach (DictionaryEntry entry in dictionary)
            {
                var key = (string)entry.Key;
                if (Comparison.IsSensitiveName(key))
                    throw Unsupported();
                budget.Size(key.Length);
                Check(entry.Value, type.GetGenericArguments()[1], depth + 1, seen, budget);
            }
            return;
        }

        if (value is IEnumerable || type == typeof(object) || type.Assembly == typeof(object).Assembly ||
            Attribute.IsDefined(type, typeof(JsonConverterAttribute), inherit: true) ||
            Attribute.IsDefined(type, typeof(JsonPolymorphicAttribute), inherit: true) ||
            Attribute.IsDefined(type, typeof(JsonDerivedTypeAttribute), inherit: true))
            throw Unsupported();

        if (type.GetMembers(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Any(member => Attribute.IsDefined(member, typeof(JsonIncludeAttribute), inherit: true)))
            throw Unsupported();

        foreach (var member in Shape.For(type).Members.Values)
        {
            if (member.Ignored || Comparison.IsSensitiveName(member.Info.Name) ||
                member.Info.GetCustomAttribute<JsonPropertyNameAttribute>() is { Name: var alias } && Comparison.IsSensitiveName(alias) ||
                Attribute.IsDefined(member.Info, typeof(JsonIgnoreAttribute), inherit: true) ||
                Attribute.IsDefined(member.Info, typeof(JsonConverterAttribute), inherit: true) ||
                Attribute.IsDefined(member.Info, typeof(JsonExtensionDataAttribute), inherit: true))
                throw Unsupported();
            budget.Size(member.Info.Name.Length);
            Check(member.Read(value), member.ValueType, depth + 1, seen, budget);
        }
    }

    private static void Items(ICollection values, Type itemType, int depth, HashSet<object> seen, SnapshotBudget budget)
    {
        if (values.Count > Diff.Defaults.MaxCollectionSize)
            throw Unsupported();
        foreach (var item in values)
            Check(item, itemType, depth + 1, seen, budget);
    }

    private sealed class SnapshotBudget
    {
        private int nodes;
        private long size;

        public void Visit(int depth)
        {
            if (++nodes > Diff.Defaults.MaxNodes || depth > Diff.Defaults.MaxDepth)
                throw Unsupported();
            Size(1);
        }

        public void Size(int length)
        {
            size += length;
            if (size > Diff.Defaults.MaxInputSize)
                throw Unsupported();
        }
    }

    private static NotSupportedException Unsupported() =>
        new("The model cannot be patched losslessly within the supported type, privacy and size constraints.");
}
