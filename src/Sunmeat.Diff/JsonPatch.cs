using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Sunmeat.Diff;

/// <summary>An operation failed its RFC 6902 precondition. Messages omit document values.</summary>
public sealed class DiffPatchConflictException : InvalidOperationException
{
    internal DiffPatchConflictException(string message) : base(message) { }
}

public static partial class Diff
{
    /// <summary>Creates an RFC 6902 patch with add, remove and replace operations.</summary>
    public static string CreateJsonPatch(string source, string target) => JsonPatch.Create(source, target, Defaults);

    /// <summary>Applies add, remove, replace, move, copy and test to an independent parsed document.</summary>
    public static string ApplyJsonPatch(string source, string patch, DiffOptions? limits = null) => JsonPatch.Apply(source, patch, Settings(limits));

    /// <summary>Constructs an inverse patch using the original document and the applied target.</summary>
    public static string ReverseJsonPatch(string original, string patch) =>
        CreateJsonPatch(ApplyJsonPatch(original, patch), original);
}

internal static class JsonPatch
{
    public static string Create(string source, string target, DiffOptions limits)
    {
        using var before = Parse(source, limits);
        using var after = Parse(target, limits);
        var operations = new JsonArray();
        var work = new Budget(limits);
        Generate(before.RootElement, after.RootElement, "", operations, limits, work);
        var patch = operations.ToJsonString();
        if (patch.Length > limits.MaxInputSize)
            throw new InvalidOperationException("The generated patch exceeds the document size limit.");
        return patch;
    }

    public static string Apply(string source, string patch, DiffOptions limits)
    {
        using var original = Parse(source, limits);
        using var instructions = Parse(patch, limits);
        if (instructions.RootElement.ValueKind != JsonValueKind.Array || instructions.RootElement.GetArrayLength() > limits.MaxChanges)
            throw new FormatException("A patch must be an array within the operation limit.");
        var state = new Document(Clone(original.RootElement));
        var budget = new Budget(limits);
        foreach (var operation in instructions.RootElement.EnumerateArray())
        {
            if (operation.ValueKind != JsonValueKind.Object)
                throw new FormatException("Each patch operation must be an object.");
            var name = RequiredString(operation, "op");
            var path = DiffPath.ParsePointer(RequiredString(operation, "path"), limits.MaxDepth);
            budget.Visit(0);
            switch (name)
            {
                case "add":
                    state.Add(path, Clone(RequiredValue(operation)));
                    break;
                case "remove":
                    state.Remove(path);
                    break;
                case "replace":
                    state.Remove(path);
                    state.Add(path, Clone(RequiredValue(operation)));
                    break;
                case "copy":
                    var copyFrom = DiffPath.ParsePointer(RequiredString(operation, "from"), limits.MaxDepth);
                    state.Add(path, state.At(copyFrom)?.DeepClone());
                    break;
                case "move":
                    var from = DiffPath.ParsePointer(RequiredString(operation, "from"), limits.MaxDepth);
                    if (path.Length > from.Length && path.AsSpan(0, from.Length).SequenceEqual(from))
                        throw Conflict("A value cannot be moved into its own descendant.");
                    var value = state.At(from);
                    if (!path.AsSpan().SequenceEqual(from))
                    {
                        state.Remove(from);
                        state.Add(path, value);
                    }
                    break;
                case "test":
                    var expected = RequiredValue(operation);
                    using (var current = JsonDocument.Parse(Encode(state.At(path)), new JsonDocumentOptions { MaxDepth = 256 }))
                    {
                        if (!Exact(current.RootElement, expected, budget, 0))
                            throw Conflict("A patch test operation failed.");
                    }
                    break;
                default:
                    throw new FormatException("The patch contains an unknown operation.");
            }

            // Bound each intermediate state before the next operation can copy a subtree.
            if (state.Present)
                Measure(state.Root, budget, limits);
        }

        if (!state.Present)
            throw Conflict("A successful patch must leave a JSON document.");
        var result = Encode(state.Root);
        if (result.Length > limits.MaxInputSize)
            throw Conflict("The patched document exceeds the configured size.");
        return result;
    }

    internal static bool Equivalent(string first, string second, DiffOptions limits)
    {
        using var left = Parse(first, limits);
        using var right = Parse(second, limits);
        return Exact(left.RootElement, right.RootElement, new Budget(limits), 0);
    }

    private static JsonDocument Parse(string value, DiffOptions limits)
    {
        ArgumentNullException.ThrowIfNull(value);
        var document = JsonInput.Parse(value, limits);
        try
        {
            CheckTree(document.RootElement, new Budget(limits), 0, limits);
            return document;
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    private static void CheckTree(JsonElement value, Budget budget, int depth, DiffOptions limits)
    {
        budget.Visit(depth);
        switch (value.ValueKind)
        {
            case JsonValueKind.Array:
                if (value.GetArrayLength() > limits.MaxCollectionSize)
                    throw Conflict("A patch document exceeds the allowed collection size.");
                foreach (var item in value.EnumerateArray())
                    CheckTree(item, budget, depth + 1, limits);
                break;
            case JsonValueKind.Object:
                var count = 0;
                foreach (var property in value.EnumerateObject())
                {
                    if (++count > limits.MaxCollectionSize)
                        throw Conflict("A patch object exceeds the allowed property count.");
                    CheckTree(property.Value, budget, depth + 1, limits);
                }
                break;
        }
    }

    private static void Measure(JsonNode? node, Budget budget, DiffOptions limits)
    {
        long size = 0;
        Walk(node, 0);
        if (size > limits.MaxInputSize)
            throw Conflict("The patched document exceeds the configured size.");

        void Walk(JsonNode? item, int depth)
        {
            budget.Visit(depth);
            size += 4;
            if (item is JsonObject obj)
            {
                if (obj.Count > limits.MaxCollectionSize)
                    throw Conflict("A patched object exceeds the configured property count.");
                foreach (var (name, value) in obj)
                {
                    size += JsonEncodedText.Encode(name).EncodedUtf8Bytes.Length;
                    Walk(value, depth + 1);
                    if (size > limits.MaxInputSize)
                        break;
                }
            }
            else if (item is JsonArray array)
            {
                if (array.Count > limits.MaxCollectionSize)
                    throw Conflict("A patched array exceeds the configured item count.");
                foreach (var element in array)
                {
                    Walk(element, depth + 1);
                    if (size > limits.MaxInputSize)
                        break;
                }
            }
            else if (item is not null)
            {
                size += item.ToJsonString().Length;
            }
        }
    }

    private static void Generate(JsonElement before, JsonElement after, string path, JsonArray operations, DiffOptions limits, Budget budget)
    {
        budget.Visit(path.Count(character => character == '/'));
        if (before.ValueKind == JsonValueKind.Object && after.ValueKind == JsonValueKind.Object)
        {
            var left = before.EnumerateObject().ToDictionary(item => item.Name, item => item.Value, StringComparer.Ordinal);
            var right = after.EnumerateObject().ToDictionary(item => item.Name, item => item.Value, StringComparer.Ordinal);
            foreach (var property in left.OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                var child = path + "/" + DiffPath.EscapePointer(property.Key);
                if (right.TryGetValue(property.Key, out var value))
                    Generate(property.Value, value, child, operations, limits, budget);
                else
                    Add("remove", child);
            }
            foreach (var property in right.OrderBy(item => item.Key, StringComparer.Ordinal))
                if (!left.ContainsKey(property.Key))
                    Add("add", path + "/" + DiffPath.EscapePointer(property.Key), property.Value);
            return;
        }

        if (before.ValueKind == JsonValueKind.Array && after.ValueKind == JsonValueKind.Array)
        {
            var a = before.EnumerateArray().ToArray();
            var b = after.EnumerateArray().ToArray();
            var common = Math.Min(a.Length, b.Length);
            for (var i = 0; i < common; i++)
                Generate(a[i], b[i], Index(path, i), operations, limits, budget);
            for (var i = a.Length - 1; i >= common; i--)
                Add("remove", Index(path, i));
            for (var i = common; i < b.Length; i++)
                Add("add", Index(path, i), b[i]);
            return;
        }

        if (!Exact(before, after, budget, 0))
            Add("replace", path, after);

        void Add(string operation, string at, JsonElement value = default)
        {
            if (operations.Count >= limits.MaxChanges)
                throw Conflict("The generated patch exceeds the operation limit.");
            budget.Emit(40L + JsonEncodedText.Encode(at).EncodedUtf8Bytes.Length +
                (value.ValueKind == JsonValueKind.Undefined ? 0 : value.GetRawText().Length));
            var item = new JsonObject { ["op"] = operation, ["path"] = at };
            if (value.ValueKind != JsonValueKind.Undefined)
                item["value"] = Clone(value);
            operations.Add(item);
        }

        static string Index(string parent, int index) => parent + "/" + index.ToString(CultureInfo.InvariantCulture);
    }

    private static bool Exact(JsonElement first, JsonElement second, Budget budget, int depth)
    {
        budget.Visit(depth);
        if (first.ValueKind != second.ValueKind)
            return false;
        switch (first.ValueKind)
        {
            case JsonValueKind.Object:
                var right = second.EnumerateObject().ToDictionary(property => property.Name, property => property.Value, StringComparer.Ordinal);
                var count = 0;
                foreach (var property in first.EnumerateObject())
                {
                    if (!right.TryGetValue(property.Name, out var value) || !Exact(property.Value, value, budget, depth + 1))
                        return false;
                    count++;
                }
                return count == right.Count;
            case JsonValueKind.Array:
                if (first.GetArrayLength() != second.GetArrayLength())
                    return false;
                var rightItems = second.EnumerateArray();
                foreach (var item in first.EnumerateArray())
                    if (!rightItems.MoveNext() || !Exact(item, rightItems.Current, budget, depth + 1))
                        return false;
                return true;
            case JsonValueKind.Number:
                return Scalars.NumbersEqual(first.GetRawText(), second.GetRawText(), Diff.Defaults);
            case JsonValueKind.String:
                return string.Equals(first.GetString(), second.GetString(), StringComparison.Ordinal);
            default:
                return true;
        }
    }

    private static string RequiredString(JsonElement operation, string property) =>
        operation.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! :
            throw new FormatException("A patch operation is missing a required string field.");

    private static JsonElement RequiredValue(JsonElement operation) => operation.TryGetProperty("value", out var value)
        ? value : throw new FormatException("A patch operation is missing its value.");

    private static JsonNode? Clone(JsonElement value) => JsonNode.Parse(value.GetRawText(), documentOptions: new JsonDocumentOptions { MaxDepth = 256 });

    private static string Encode(JsonNode? value) => value?.ToJsonString() ?? "null";

    private static DiffPatchConflictException Conflict(string message) => new(message);

    private sealed class Budget(DiffOptions limits)
    {
        private int visits;
        private long emitted;

        public void Emit(long length)
        {
            emitted += length;
            if (emitted > limits.MaxInputSize)
                throw Conflict("The generated patch exceeds the document size limit.");
        }

        public void Visit(int depth)
        {
            if (++visits > limits.MaxNodes || depth > limits.MaxDepth)
                throw Conflict("The patch exceeded the configured work or depth limit.");
        }
    }

    private sealed class Document(JsonNode? root)
    {
        public JsonNode? Root { get; private set; } = root;
        public bool Present { get; private set; } = true;

        public JsonNode? At(ReadOnlySpan<string> pointer)
        {
            if (!Present)
                throw Conflict("The path does not exist.");
            var current = Root;
            foreach (var token in pointer)
            {
                current = current switch
                {
                    JsonObject obj when obj.TryGetPropertyValue(token, out var value) => value,
                    JsonArray array => array[Index(token, array.Count, append: false)],
                    _ => throw Conflict("The path does not exist.")
                };
            }
            return current;
        }

        public void Remove(string[] pointer)
        {
            if (pointer.Length == 0)
            {
                _ = At(pointer);
                Root = null;
                Present = false;
                return;
            }

            var parent = At(pointer.AsSpan(0, pointer.Length - 1));
            var token = pointer[^1];
            if (parent is JsonObject obj && obj.Remove(token))
                return;
            if (parent is JsonArray array)
            {
                array.RemoveAt(Index(token, array.Count, append: false));
                return;
            }
            throw Conflict("The path to remove does not exist.");
        }

        public void Add(string[] pointer, JsonNode? value)
        {
            if (pointer.Length == 0)
            {
                Root = value;
                Present = true;
                return;
            }

            var parent = At(pointer.AsSpan(0, pointer.Length - 1));
            var token = pointer[^1];
            if (parent is JsonObject obj)
                obj[token] = value;
            else if (parent is JsonArray array)
                array.Insert(Index(token, array.Count, append: true), value);
            else
                throw Conflict("The parent of the destination does not exist.");
        }

        private static int Index(string token, int count, bool append)
        {
            if (append && token == "-")
                return count;
            if (token.Length == 0 || token.Length > 1 && token[0] == '0' ||
                token.Any(character => !char.IsAsciiDigit(character)) ||
                !int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var result) ||
                result > count || result == count && !append)
                throw Conflict("The array index is invalid for the operation.");
            return result;
        }
    }
}
