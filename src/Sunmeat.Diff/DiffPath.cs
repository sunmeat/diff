using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;

namespace Sunmeat.Diff;

/// <summary>Distinguishes a named member, an index, and the two forms of keyed lookup.</summary>
public enum DiffSegmentKind
{
    /// <summary>Public member or document property.</summary>
    Member,
    /// <summary>Zero-based ordered position.</summary>
    Index,
    /// <summary>Dictionary key.</summary>
    Key,
    /// <summary>A key assigned by a collection selector.</summary>
    Identity
}

/// <summary>A typed segment of a difference path.</summary>
public readonly record struct DiffSegment(DiffSegmentKind Kind, string Value)
{
    /// <summary>Runtime type name for a non-string key, used to disambiguate equal display labels.</summary>
    public string? KeyType { get; init; }
}

/// <summary>An immutable, typed path from the root of a comparison.</summary>
public sealed class DiffPath : IEquatable<DiffPath>
{
    private readonly ImmutableArray<DiffSegment> segments;

    private DiffPath(ImmutableArray<DiffSegment> segments) => this.segments = segments;

    /// <summary>The root path.</summary>
    public static DiffPath Root { get; } = new([]);

    /// <summary>Segments in root-to-leaf order.</summary>
    public ImmutableArray<DiffSegment> Segments => segments;

    /// <summary>Appends a typed segment.</summary>
    public DiffPath Append(DiffSegmentKind kind, string value, string? keyType = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new DiffPath(segments.Add(new DiffSegment(kind, value) { KeyType = keyType }));
    }

    /// <summary>Appends a named member.</summary>
    public DiffPath Member(string name) => Append(DiffSegmentKind.Member, name);

    /// <summary>Appends a zero-based index.</summary>
    public DiffPath Index(long index) => Append(DiffSegmentKind.Index, index.ToString(CultureInfo.InvariantCulture));

    /// <summary>Formats a path with RFC 6901 escaping. Stable identities have no JSON Pointer mapping.</summary>
    public string ToJsonPointer()
    {
        if (segments.Any(item => item.Kind == DiffSegmentKind.Identity || item.Kind == DiffSegmentKind.Key && item.KeyType is not null))
            throw new InvalidOperationException("A keyed identity or non-string dictionary key cannot be mapped directly to a JSON Pointer.");
        return string.Concat(segments.Select(item => "/" + EscapePointer(item.Value)));
    }

    /// <inheritdoc />
    public override string ToString()
    {
        if (segments.IsEmpty)
            return "$";
        var result = new System.Text.StringBuilder();
        foreach (var segment in segments)
        {
            if (segment.Kind == DiffSegmentKind.Member && IsIdentifier(segment.Value))
            {
                if (result.Length != 0)
                    result.Append('.');
                result.Append(segment.Value);
            }
            else if (segment.Kind == DiffSegmentKind.Index)
                result.Append('[').Append(segment.Value).Append(']');
            else if (segment.Kind == DiffSegmentKind.Identity)
                result.Append("[Id=").Append(JsonSerializer.Serialize(segment.Value)).Append(']');
            else
            {
                result.Append('[');
                if (segment.KeyType is not null)
                    result.Append(segment.KeyType).Append(':');
                result.Append(JsonSerializer.Serialize(segment.Value)).Append(']');
            }
        }
        return result.ToString();
    }

    /// <inheritdoc />
    public bool Equals(DiffPath? other) => other is not null && segments.SequenceEqual(other.segments);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is DiffPath other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var segment in segments)
            hash.Add(segment);
        return hash.ToHashCode();
    }

    internal static string EscapePointer(string token) => token.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    internal static string[] ParsePointer(string pointer, int maxDepth)
    {
        if (pointer.Length == 0)
            return [];
        if (pointer[0] != '/')
            throw new FormatException("A nonempty JSON Pointer must begin with a slash.");
        var parts = pointer[1..].Split('/', maxDepth + 1);
        if (parts.Length > maxDepth)
            throw new FormatException("The JSON Pointer exceeds the configured depth.");
        for (var i = 0; i < parts.Length; i++)
        {
            var token = parts[i];
            for (var j = 0; j < token.Length; j++)
                if (token[j] == '~' && (++j == token.Length || token[j] is not ('0' or '1')))
                    throw new FormatException("The JSON Pointer contains an invalid escape.");
            parts[i] = token.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
        }
        return parts;
    }

    private static bool IsIdentifier(string value) => value.Length != 0 && (char.IsLetter(value[0]) || value[0] == '_') &&
        value.All(character => char.IsLetterOrDigit(character) || character == '_');
}
