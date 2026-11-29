using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace Sunmeat.Diff;

public static partial class Diff
{
    /// <summary>Compares JSON objects by property names and arrays by position or multiset policy.</summary>
    public static DiffResult CompareJson(string first, string second, DiffOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var settings = Settings(options);
        var changes = new ChangeBuffer(settings);
        if (first.Length > settings.MaxInputSize || second.Length > settings.MaxInputSize)
        {
            changes.FinishEarly(DiffLimit.InputSize);
            return changes.ToResult();
        }

        using var a = JsonInput.Parse(first, settings);
        using var b = JsonInput.Parse(second, settings);
        new JsonComparison(settings, changes).Walk(a.RootElement, b.RootElement, DiffPath.Root, 0, record: true);
        return changes.ToResult();
    }

    /// <summary>Compares XML elements, expanded attribute names and ordered child nodes.</summary>
    public static DiffResult CompareXml(string first, string second, XmlDiffOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        options ??= new XmlDiffOptions();
        var settings = Settings(options.Comparison);
        var changes = new ChangeBuffer(settings);
        if (first.Length > settings.MaxInputSize || second.Length > settings.MaxInputSize)
        {
            changes.FinishEarly(DiffLimit.InputSize);
            return changes.ToResult();
        }

        var left = XmlInput.Read(first, options, settings, changes);
        var right = changes.Stopped ? null : XmlInput.Read(second, options, settings, changes);
        if (!changes.Stopped)
            new Comparison(settings, changes).Compare(left, right);
        return changes.ToResult();
    }
}

/// <summary>Controls XML normalization before structural comparison.</summary>
public sealed record XmlDiffOptions
{
    /// <summary>Shared limits and report culture.</summary>
    public DiffOptions? Comparison { get; init; }
    /// <summary>Excludes comments. By default they are compared.</summary>
    public bool IgnoreComments { get; init; }
    /// <summary>Ignores formatting whitespace between child elements while retaining mixed text and xml:space.</summary>
    public bool IgnoreInsignificantWhitespace { get; init; } = true;
    /// <summary>Compares attributes by expanded name independent of source order.</summary>
    public bool IgnoreAttributeOrder { get; init; } = true;
    /// <summary>Treats CDATA sections separately from text nodes.</summary>
    public bool PreserveCdata { get; init; }
}

internal static class JsonInput
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static JsonDocument Parse(string source, DiffOptions options)
    {
        if (source.Length > options.MaxInputSize)
            throw new ArgumentException("The JSON input exceeds the configured size.");
        JsonDocument? parsed = null;
        try
        {
            _ = StrictUtf8.GetByteCount(source);
            parsed = JsonDocument.Parse(source, new JsonDocumentOptions { MaxDepth = 256 });
            ValidateTokens(parsed.RootElement);
            return parsed;
        }
        catch (Exception error) when (error is JsonException or EncoderFallbackException or InvalidOperationException)
        {
            parsed?.Dispose();
            throw new FormatException("The JSON document is invalid or exceeds the supported parse depth.");
        }
        catch
        {
            parsed?.Dispose();
            throw;
        }
    }

    private static void ValidateTokens(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new FormatException("The JSON document contains a duplicate property.");
                ValidateTokens(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                ValidateTokens(item);
        }
        else if (element.ValueKind == JsonValueKind.String)
        {
            // System.Text.Json materializes string escapes lazily, including Unicode validation.
            _ = element.GetString();
        }
    }
}

internal sealed class JsonComparison(DiffOptions options, ChangeBuffer changes)
{
    public bool Walk(JsonElement left, JsonElement right, DiffPath path, int depth, bool record, bool masked = false)
    {
        if (!changes.Visit(depth))
            return false;

        if (record && !masked && Comparison.IsRedacted(path, options))
        {
            if (Walk(left, right, path, depth, record: false, masked: true))
                return true;
            return Add(path, left, right, DiffChangeKind.Modified, record, masked: true);
        }

        if (left.ValueKind != right.ValueKind)
        {
            var kind = left.ValueKind == JsonValueKind.Undefined ? DiffChangeKind.Added :
                right.ValueKind == JsonValueKind.Undefined ? DiffChangeKind.Removed :
                left.ValueKind is JsonValueKind.True or JsonValueKind.False && right.ValueKind is JsonValueKind.True or JsonValueKind.False
                    ? DiffChangeKind.Modified : DiffChangeKind.TypeChanged;
            return Add(path, left, right, kind, record);
        }

        return left.ValueKind switch
        {
            JsonValueKind.Object => Objects(left, right, path, depth, record),
            JsonValueKind.Array => Arrays(left, right, path, depth, record),
            JsonValueKind.Number => Scalars.NumbersEqual(left.GetRawText(), right.GetRawText(), options) ||
                Add(path, left, right, DiffChangeKind.Modified, record),
            JsonValueKind.String => Scalars.TextEquals(left.GetString()!, right.GetString()!, options) ||
                Add(path, left, right, DiffChangeKind.Modified, record),
            _ => true
        };
    }

    private bool Objects(JsonElement left, JsonElement right, DiffPath path, int depth, bool record)
    {
        var a = ReadProperties(left);
        var b = ReadProperties(right);
        var equal = true;
        foreach (var name in a.Keys.Concat(b.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            if (changes.Stopped)
                return false;
            var child = path.Member(name);
            if (Comparison.Ignored(child, options))
                continue;
            a.TryGetValue(name, out var before);
            b.TryGetValue(name, out var after);
            if (!Walk(before, after, child, depth + 1, record))
            {
                equal = false;
                if (!record)
                    break;
            }
        }
        return equal && !changes.Stopped;
    }

    private Dictionary<string, JsonElement> ReadProperties(JsonElement value)
    {
        var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (changes.Stopped)
            return properties;
        foreach (var property in value.EnumerateObject())
        {
            if (properties.Count == options.MaxCollectionSize)
            {
                changes.FinishEarly(DiffLimit.Collection);
                break;
            }
            properties.Add(property.Name, property.Value);
        }
        return properties;
    }

    private bool Arrays(JsonElement left, JsonElement right, DiffPath path, int depth, bool record)
    {
        var a = left.GetArrayLength();
        var b = right.GetArrayLength();
        if (a > options.MaxCollectionSize || b > options.MaxCollectionSize)
        {
            changes.FinishEarly(DiffLimit.Collection);
            return false;
        }
        var oldItems = left.EnumerateArray().ToArray();
        var newItems = right.EnumerateArray().ToArray();
        var equal = true;
        if (!options.IgnoreCollectionOrder)
        {
            for (var i = 0; i < Math.Max(a, b) && !changes.Stopped; i++)
            {
                var child = path.Index(i);
                if (!Comparison.Ignored(child, options) && !Walk(i < a ? oldItems[i] : default, i < b ? newItems[i] : default, child, depth + 1, record))
                {
                    equal = false;
                    if (!record)
                        return false;
                }
            }
            return equal && !changes.Stopped;
        }

        var consumed = new bool[b];
        for (var i = 0; i < b; i++)
            consumed[i] = Comparison.Ignored(path.Index(i), options);
        for (var i = 0; i < a && !changes.Stopped; i++)
        {
            var child = path.Index(i);
            if (Comparison.Ignored(child, options))
                continue;

            var match = -1;
            for (var j = 0; j < b && !changes.Stopped; j++)
            {
                if (!consumed[j] && Walk(oldItems[i], newItems[j], child, depth + 1, record: false))
                {
                    match = j;
                    break;
                }
            }
            if (match >= 0)
                consumed[match] = true;
            else
            {
                equal = false;
                if (!record)
                    return false;
                Add(child, oldItems[i], default, DiffChangeKind.Removed, record);
            }
        }
        for (var i = 0; i < b && !changes.Stopped; i++)
        {
            if (!consumed[i])
            {
                equal = false;
                if (!record)
                    return false;
                Add(path.Index(i), default, newItems[i], DiffChangeKind.Added, record);
            }
        }
        return equal && !changes.Stopped;
    }

    private bool Add(DiffPath path, JsonElement left, JsonElement right, DiffChangeKind kind, bool record, bool masked = false)
    {
        if (record)
        {
            var redact = masked || Comparison.IsRedacted(path, options);
            changes.Add(new DiffChange(path, kind, Value(left, redact), Value(right, redact)));
        }
        return false;
    }

    private DiffValue Value(JsonElement element, bool redact)
    {
        if (element.ValueKind == JsonValueKind.Undefined)
            return DiffValue.Missing;
        if (redact)
            return DiffValue.Redacted;
        return element.ValueKind switch
        {
            JsonValueKind.Null => DiffValue.Null,
            JsonValueKind.Array => DiffValue.Display("[Array]"),
            JsonValueKind.Object => DiffValue.Display("[Object]"),
            JsonValueKind.String => DiffValue.Display(changes.Bound(element.GetString()!)),
            _ => DiffValue.Display(changes.Bound(element.GetRawText()))
        };
    }
}

internal static class XmlInput
{
    public static XmlValue? Read(string source, XmlDiffOptions options, DiffOptions settings, ChangeBuffer changes)
    {
        var readerSettings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = settings.MaxInputSize,
            MaxCharactersFromEntities = 1
        };
        try
        {
            using (var input = new StringReader(source))
            using (var check = XmlReader.Create(input, readerSettings))
            {
                while (check.Read())
                {
                    if (check.Depth > settings.MaxDepth)
                    {
                        changes.FinishEarly(DiffLimit.Depth);
                        return null;
                    }
                }
            }
            using var text = new StringReader(source);
            using var reader = XmlReader.Create(text, readerSettings);
            var document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
            return new XmlValue("Document", "", "", [], NormalizeNodes(document, options, false, false));
        }
        catch (XmlException)
        {
            throw new FormatException("The XML document is malformed or uses a prohibited declaration.");
        }
    }

    private static XmlValue[] NormalizeNodes(XContainer owner, XmlDiffOptions options, bool preserveSpace, bool redact)
    {
        var result = new List<XmlValue>();
        StringBuilder? pending = null;
        redact |= owner is XElement parent && Comparison.IsSensitiveName(parent.Name.LocalName, options.Comparison);
        var ignoreWhitespace = options.IgnoreInsignificantWhitespace && !preserveSpace &&
            (owner is XDocument || owner.Elements().Any() && !owner.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)));
        foreach (var child in owner.Nodes())
        {
            switch (child)
            {
                case XElement element:
                    var attributes = element.Attributes().Where(item => !item.IsNamespaceDeclaration);
                    if (options.IgnoreAttributeOrder)
                        attributes = attributes.OrderBy(item => item.Name.ToString(), StringComparer.Ordinal);

                    var space = (string?)element.Attribute(XNamespace.Xml + "space");
                    Emit(new XmlValue("Element", element.Name.ToString(), "",
                        attributes.Select(item => new XmlAttributeValue(item.Name.ToString(),
                            redact || Comparison.IsSensitiveName(item.Name.LocalName, options.Comparison) ? new MaskedXml(item.Value) : item.Value)).ToArray(),
                        NormalizeNodes(element, options, space == "preserve" || space != "default" && preserveSpace, redact)));
                    break;
                case XComment comment when !options.IgnoreComments:
                    Emit(new XmlValue("Comment", "", Content(comment.Value), [], []));
                    break;
                case XProcessingInstruction instruction:
                    Emit(new XmlValue("Instruction", instruction.Target, Content(instruction.Data), [], []));
                    break;
                case XCData cdata when options.PreserveCdata:
                    Emit(new XmlValue("Cdata", "", Content(cdata.Value), [], []));
                    break;
                case XText text when !ignoreWhitespace || !string.IsNullOrWhiteSpace(text.Value):
                    (pending ??= new StringBuilder()).Append(text.Value);
                    break;
            }
        }
        FlushText();
        return result.ToArray();

        void Emit(XmlValue value)
        {
            FlushText();
            result.Add(value);
        }

        void FlushText()
        {
            if (pending is { Length: > 0 })
                result.Add(new XmlValue("Text", "", Content(pending.ToString()), [], []));
            pending = null;
        }

        object Content(string text) => redact ? new MaskedXml(text) : text;
    }

    internal sealed record XmlAttributeValue(string Name, object Value);
    internal sealed record XmlValue(string Kind, string Name, object Content, XmlAttributeValue[] Attributes, XmlValue[] Children);

    // The comparer treats this value as opaque and its display form never exposes the raw source.
    internal sealed class MaskedXml(string text)
    {
        internal string Text => text;
    }
}
