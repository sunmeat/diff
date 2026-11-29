using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Sunmeat.Diff;

internal static class Scalars
{
    public static bool IsScalar(Type type) => type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) ||
        type == typeof(Int128) || type == typeof(UInt128) || type == typeof(BigInteger) || type == typeof(Half) ||
        type == typeof(Guid) || type == typeof(DateOnly) || type == typeof(TimeOnly) || type == typeof(TimeSpan) ||
        type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(Uri) || type == typeof(Version);

    public static bool Equal(object left, object right, DiffOptions options)
    {
        if (left is string a && right is string b)
            return TextEquals(a, b, options);
        if (TryNumber(left, out var x) && TryNumber(right, out var y))
        {
            if (left.GetType() == right.GetType() && left.Equals(right))
                return true;
            return NumbersEqual(x, y, options);
        }

        if (left.GetType() == right.GetType() && options.DateTimeTolerance != TimeSpan.Zero &&
            TryTicks(left, out var first) && TryTicks(right, out var second))
            return Math.Abs((decimal)first - second) <= options.DateTimeTolerance.Ticks;
        return left.Equals(right);
    }

    public static bool TextEquals(string a, string b, DiffOptions options)
    {
        var comparison = options.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!options.IgnoreWhitespace)
            return string.Equals(a, b, comparison);

        a = string.Concat(a.Where(character => !char.IsWhiteSpace(character)));
        b = string.Concat(b.Where(character => !char.IsWhiteSpace(character)));
        return string.Equals(a, b, comparison);
    }

    public static bool NumbersEqual(string first, string second, DiffOptions options)
    {
        if (first == second)
            return true;
        if (first is "NaN" or "Infinity" or "-Infinity" || second is "NaN" or "Infinity" or "-Infinity")
            return false;
        if (NormalizeNumber(first).Equals(NormalizeNumber(second)))
            return true;
        if (options.AbsoluteNumericTolerance == 0 && options.RelativeNumericTolerance == 0)
            return false;

        if (decimal.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out var exactA) &&
            decimal.TryParse(second, NumberStyles.Float, CultureInfo.InvariantCulture, out var exactB) &&
            (exactA != exactB || exactA != 0) && !NearDecimalLimit(exactA) && !NearDecimalLimit(exactB) &&
            options.AbsoluteNumericTolerance is 0 or (>= 1e-28 and < 1e27) &&
            options.RelativeNumericTolerance is 0 or (>= 1e-28 and <= 1))
        {
            var delta = Math.Abs(exactA - exactB);
            return delta <= (decimal)options.AbsoluteNumericTolerance ||
                delta <= (decimal)options.RelativeNumericTolerance * Math.Max(Math.Abs(exactA), Math.Abs(exactB));
        }

        if (!double.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out var a) ||
            !double.TryParse(second, NumberStyles.Float, CultureInfo.InvariantCulture, out var b) ||
            !double.IsFinite(a) || !double.IsFinite(b) || a == b)
            return false;
        var scale = Math.Max(Math.Abs(a), Math.Abs(b));
        return Math.Abs(a - b) <= options.AbsoluteNumericTolerance ||
            options.RelativeNumericTolerance > 0 && Math.Abs(a / scale - b / scale) <= options.RelativeNumericTolerance;
    }

    private static bool NearDecimalLimit(decimal number) => number > decimal.MaxValue / 2 || number < decimal.MinValue / 2;

    internal static (bool Negative, string Digits, BigInteger Exponent) NormalizeNumber(string value)
    {
        var input = value.AsSpan();
        var negative = input.Length > 0 && input[0] == '-';
        if (negative)
            input = input[1..];
        var exponentOffset = input.IndexOfAny('e', 'E');
        var exponent = BigInteger.Zero;
        if (exponentOffset >= 0)
        {
            var suffix = input[(exponentOffset + 1)..];
            if (suffix.Length > 32)
                throw new FormatException("The numeric exponent exceeds the supported arithmetic range.");
            exponent = BigInteger.Parse(suffix, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            input = input[..exponentOffset];
        }
        var point = input.IndexOf('.');
        if (point >= 0)
            exponent -= input.Length - point - 1;
        var digits = point < 0 ? input.ToString() : string.Concat(input[..point], input[(point + 1)..]);
        var start = 0;
        while (start < digits.Length && digits[start] == '0')
            start++;
        if (start == digits.Length)
            return (false, "0", BigInteger.Zero);
        var end = digits.Length;
        while (digits[end - 1] == '0')
            end--;
        return (negative, digits[start..end], exponent + digits.Length - end);
    }

    private static bool TryNumber(object value, out string result)
    {
        switch (value)
        {
            case byte or sbyte or short or ushort or int or uint or long or ulong or nint or nuint or
                decimal or BigInteger or Int128 or UInt128:
                result = ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture);
                return true;
            case double number:
                result = number.ToString("R", CultureInfo.InvariantCulture);
                return true;
            case float number:
                result = number.ToString("R", CultureInfo.InvariantCulture);
                return true;
            case Half number:
                result = number.ToString("R", CultureInfo.InvariantCulture);
                return true;
            default:
                result = "";
                return false;
        }
    }

    private static bool TryTicks(object value, out long ticks)
    {
        switch (value)
        {
            case DateTime date: ticks = date.Ticks; return true;
            case DateTimeOffset date: ticks = date.UtcTicks; return true;
            case DateOnly date: ticks = (long)date.DayNumber * TimeSpan.TicksPerDay; return true;
            case TimeOnly time: ticks = time.Ticks; return true;
            case TimeSpan time: ticks = time.Ticks; return true;
            default: ticks = 0; return false;
        }
    }

    public static string Display(object value) => value switch
    {
        string text => text,
        char character => character.ToString(),
        Enum item => item.ToString(),
        DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset date => date.ToString("O", CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("O", CultureInfo.InvariantCulture),
        TimeOnly time => time.ToString("O", CultureInfo.InvariantCulture),
        Uri uri => uri.OriginalString,
        Version version => version.ToString(),
        IFormattable scalar when IsScalar(value.GetType()) => scalar.ToString(null, CultureInfo.InvariantCulture),
        bool truth => truth ? "true" : "false",
        _ => "[" + value.GetType().Name + "]"
    };

    public static string Key(object? value)
    {
        if (value is ITuple tuple)
        {
            var items = new string[tuple.Length];
            for (var i = 0; i < items.Length; i++)
            {
                var item = tuple[i];
                if (item is null || item is ITuple)
                    throw new ArgumentException("Composite keys require non-null scalar components.");
                items[i] = item.GetType().Name + ":" + Key(item);
            }
            return JsonSerializer.Serialize(items);
        }

        if (value is null || !IsScalar(value.GetType()))
            throw new ArgumentException("A comparison key must be a non-null standard scalar or tuple.");
        return Display(value);
    }
}
