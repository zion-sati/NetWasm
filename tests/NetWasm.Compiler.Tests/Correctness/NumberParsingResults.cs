// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Text;

namespace NetWasm.Compiler.Tests.Correctness;

// What parsing and formatting a number produce, as one line of text. NumberParsingDifferentialCompilationTests runs
// these methods on desktop .NET 11 (the test host) and compiles this same file into the NetWasm fixture, so the two
// lines compare the runtimes, not two copies of the code.
public static class NumberParsingResults
{
    private const NumberStyles FloatStyles = NumberStyles.Float | NumberStyles.AllowThousands;

    private static readonly NumberStyles[] FloatStyleSet =
    [
        NumberStyles.None, NumberStyles.Integer, NumberStyles.Number, NumberStyles.Any,
        NumberStyles.AllowExponent | NumberStyles.AllowDecimalPoint, NumberStyles.Currency,
    ];

    private static readonly NumberStyles[] IntegerStyleSet =
    [
        NumberStyles.None, NumberStyles.Integer, NumberStyles.AllowLeadingSign,
        NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, NumberStyles.Number, NumberStyles.Any,
        NumberStyles.HexNumber, NumberStyles.AllowTrailingSign | NumberStyles.AllowLeadingSign,
    ];

    // The invariant symbols, and two cultures whose signs and separators differ from them.
    public static NumberFormatInfo[] Cultures()
    {
        var tilde = (NumberFormatInfo)NumberFormatInfo.InvariantInfo.Clone();
        tilde.NegativeSign = "~";
        tilde.PositiveSign = "#";
        tilde.NumberDecimalSeparator = ",";
        tilde.NumberGroupSeparator = ".";
        var words = (NumberFormatInfo)NumberFormatInfo.InvariantInfo.Clone();
        words.NegativeSign = "neg";
        words.NumberDecimalSeparator = "dec";
        words.NaNSymbol = "nicht";
        words.PositiveInfinitySymbol = "inf";
        words.NegativeInfinitySymbol = "-inf";
        return [NumberFormatInfo.InvariantInfo, tilde, words];
    }

    // double, float and Half from UTF-16 and double from UTF-8 with the float styles, then a hash of the other
    // styles and cultures.
    public static string ParseFloating(string text, NumberFormatInfo[] cultures)
    {
        var builder = new StringBuilder();
        var invariant = NumberFormatInfo.InvariantInfo;
        builder.Append(double.TryParse(text, FloatStyles, invariant, out var d) ? BitConverter.DoubleToInt64Bits(d).ToString("X16", invariant) : "F");
        builder.Append(' ');
        builder.Append(float.TryParse(text, FloatStyles, invariant, out var f) ? BitConverter.SingleToInt32Bits(f).ToString("X8", invariant) : "F");
        builder.Append(' ');
        builder.Append(Half.TryParse(text, FloatStyles, invariant, out var h) ? BitConverter.HalfToInt16Bits(h).ToString("X4", invariant) : "F");
        builder.Append(' ');
        builder.Append(double.TryParse(Encoding.UTF8.GetBytes(text), FloatStyles, invariant, out var u) ? BitConverter.DoubleToInt64Bits(u).ToString("X16", invariant) : "F");
        builder.Append(' ');
        var hash = 14695981039346656037UL;
        foreach (var styles in FloatStyleSet)
        {
            foreach (var culture in cultures)
            {
                hash = Mix(hash, double.TryParse(text, styles, culture, out var x) ? BitConverter.DoubleToInt64Bits(x).ToString("X16", invariant) : "F");
                hash = Mix(hash, float.TryParse(text, styles, culture, out var y) ? BitConverter.SingleToInt32Bits(y).ToString("X8", invariant) : "F");
            }
        }

        builder.Append(hash.ToString("X16", invariant));
        return builder.ToString();
    }

    // Every integer type with each style and culture, the throwing Parse overloads and UTF-8, as a hash.
    public static string ParseIntegers(string text, NumberFormatInfo[] cultures)
    {
        var invariant = NumberFormatInfo.InvariantInfo;
        var hash = 14695981039346656037UL;
        foreach (var styles in IntegerStyleSet)
        {
            foreach (var culture in cultures)
            {
                hash = Mix(hash, int.TryParse(text, styles, culture, out var a) ? a.ToString(invariant) : "F");
                hash = Mix(hash, long.TryParse(text, styles, culture, out var b) ? b.ToString(invariant) : "F");
                hash = Mix(hash, sbyte.TryParse(text, styles, culture, out var c) ? c.ToString(invariant) : "F");
                hash = Mix(hash, byte.TryParse(text, styles, culture, out var d) ? d.ToString(invariant) : "F");
                hash = Mix(hash, short.TryParse(text, styles, culture, out var e) ? e.ToString(invariant) : "F");
                hash = Mix(hash, ushort.TryParse(text, styles, culture, out var f) ? f.ToString(invariant) : "F");
                hash = Mix(hash, uint.TryParse(text, styles, culture, out var g) ? g.ToString(invariant) : "F");
                hash = Mix(hash, ulong.TryParse(text, styles, culture, out var h) ? h.ToString(invariant) : "F");
                hash = Mix(hash, Int128.TryParse(text, styles, culture, out var i) ? i.ToString(invariant) : "F");
                hash = Mix(hash, UInt128.TryParse(text, styles, culture, out var j) ? j.ToString(invariant) : "F");
            }
        }

#pragma warning disable CA1305 // The overloads without a provider are among those under test.
        hash = Mix(hash, Outcome(() => int.Parse(text).ToString(invariant)));
#pragma warning restore CA1305
        hash = Mix(hash, Outcome(() => long.Parse(text, invariant).ToString(invariant)));
        hash = Mix(hash, Outcome(() => byte.Parse(text, invariant).ToString(invariant)));
        hash = Mix(hash, Outcome(() => uint.Parse(text, NumberStyles.Integer, invariant).ToString(invariant)));
        var utf8 = Encoding.UTF8.GetBytes(text);
        hash = Mix(hash, int.TryParse(utf8, NumberStyles.Integer, invariant, out var k) ? k.ToString(invariant) : "F");
        hash = Mix(hash, ulong.TryParse(utf8, NumberStyles.Integer, invariant, out var l) ? l.ToString(invariant) : "F");
        return hash.ToString("X16", invariant);
    }

    // The shortest round-trip forms (ToString with and without a provider, TryFormat, UTF-8) of the double, float and
    // Half these bits hold, and "F2" and "E3".
    public static string FormatFloating(ulong bits, NumberFormatInfo[] cultures)
    {
        var invariant = NumberFormatInfo.InvariantInfo;
        var d = BitConverter.Int64BitsToDouble((long)bits);
        var f = BitConverter.Int32BitsToSingle((int)bits);
        var h = BitConverter.Int16BitsToHalf((short)bits);
        var builder = new StringBuilder();
#pragma warning disable CA1305, CA1830 // The overloads without a provider are among those under test.
        builder.Append(d.ToString()).Append(' ').Append(d.ToString(invariant)).Append(' ');
        builder.Append(d.ToString(cultures[1])).Append(' ').Append(d.ToString(cultures[2])).Append(' ');
        builder.Append(d.ToString("R", invariant)).Append(' ').Append(d.ToString("F2", invariant)).Append(' ');
        builder.Append(d.ToString("E3", invariant)).Append(' ');
        Span<char> chars = stackalloc char[64];
        builder.Append(d.TryFormat(chars, out var written, default, invariant) ? chars.Slice(0, written).ToString() : "F").Append(' ');
        builder.Append(d.TryFormat(chars.Slice(0, 8), out written, default, invariant) ? chars.Slice(0, written).ToString() : "F").Append(' ');
        Span<byte> bytes = stackalloc byte[64];
        builder.Append(d.TryFormat(bytes, out written, default, invariant) ? Encoding.UTF8.GetString(bytes.Slice(0, written)) : "F").Append(' ');
        builder.Append(f.ToString()).Append(' ').Append(f.ToString(cultures[2])).Append(' ');
#pragma warning restore CA1305, CA1830
        builder.Append(h.ToString(invariant)).Append(' ').Append(h.ToString(cultures[1]));
        return builder.ToString();
    }

    private static string Outcome(Func<string> parse)
    {
        try
        {
            return parse();
        }
        catch (FormatException)
        {
            return "FormatException";
        }
        catch (OverflowException)
        {
            return "OverflowException";
        }
    }

    private static ulong Mix(ulong hash, string text)
    {
        foreach (var c in text)
        {
            hash ^= c;
            hash *= 1099511628211;
        }

        hash ^= 0xFF;
        return hash * 1099511628211;
    }
}
