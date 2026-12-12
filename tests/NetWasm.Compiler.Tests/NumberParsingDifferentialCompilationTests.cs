// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Numerics;
using System.Text;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Parsing and formatting numbers on NetWasm against desktop .NET, the test host: a generated corpus of decimal strings
// (exact halfway points between neighbouring doubles, floats and Halves and values a hair either side of them,
// subnormals, overflow and underflow, long digit runs, other styles and cultures), integer strings for every integer
// type, and bit patterns to format. Correctly rounded results and the culture and NumberStyles rules are what these
// guard; the fast paths of double.Parse and int.Parse are what they cover.
public sealed class NumberParsingDifferentialCompilationTests
{
    [Fact]
    public void DecimalStringsParseAsOnDesktop()
    {
        var cultures = NumberParsingResults.Cultures();
        var inputs = DecimalCorpus(new Random(0x4e57));
        AssertFixtureMatches(
            "FloatParsingDifferential",
            inputs,
            () => inputs.Select(input => NumberParsingResults.ParseFloating(input, cultures)).ToList(),
            "NumberParsingResults.ParseFloating(Inputs[index], cultures)");
    }

    [Fact]
    public void IntegerStringsParseAsOnDesktop()
    {
        var cultures = NumberParsingResults.Cultures();
        var inputs = IntegerCorpus(new Random(0x496e74));
        AssertFixtureMatches(
            "IntegerParsingDifferential",
            inputs,
            () => inputs.Select(input => NumberParsingResults.ParseIntegers(input, cultures)).ToList(),
            "NumberParsingResults.ParseIntegers(Inputs[index], cultures)");
    }

    [Fact]
    public void FloatingValuesFormatAsOnDesktop()
    {
        var cultures = NumberParsingResults.Cultures();
        var random = new Random(0x466d74);
        var bits = new List<ulong>
        {
            0, 1UL << 63, 0x7FF0000000000000, 0xFFF0000000000000, 0x7FF8000000000000, 1, 0x7FEFFFFFFFFFFFFF,
            0x0010000000000000, 0x3FF0000000000000, 0x7F800000, 0xFF800000, 0x7FC00000, 0x7C00, 0xFC00, 0x7E00,
        };
        for (var i = 0; i < 1500; i++)
        {
            var value = (ulong)random.NextInt64(long.MinValue, long.MaxValue);
            bits.Add((i % 10) switch
            {
                0 => value & ((1UL << 52) - 1),
                1 => (ulong)BitConverter.DoubleToInt64Bits(random.Next(-1_000_000, 1_000_000) / Math.Pow(10, random.Next(0, 7))),
                2 => (value & ~0xFFFFFFFFUL) | (uint)BitConverter.SingleToInt32Bits(random.Next(0, 100_000) / MathF.Pow(10, random.Next(0, 6))),
                _ => value,
            });
        }

        var inputs = bits.Select(value => value.ToString("X16", CultureInfo.InvariantCulture)).ToList();
        AssertFixtureMatches(
            "FloatFormattingDifferential",
            inputs,
            () => bits.Select(value => NumberParsingResults.FormatFloating(value, cultures)).ToList(),
            "NumberParsingResults.FormatFloating(ulong.Parse(Inputs[index], NumberStyles.HexNumber, CultureInfo.InvariantCulture), cultures)");
    }

    // Utf8Parser keeps trailing zeros in its number buffer, and upstream's exact path counts any digit after the
    // point as a non-zero tail, so desktop's Utf8Parser.TryParse rounds these exact ties one ulp up where
    // double.Parse rounds them to even. NetWasm's Utf8Parser answers as desktop's does.
    [Fact]
    public void Utf8ParserRoundsExactTiesWithTrailingZerosAsDesktop()
    {
        List<string> inputs =
        [
            "4437000000000000000000.00000",
            "-4437000000000000000000.00000",
            "578259400000000000000.00",
            "370000000000000000000000.00E-1",
            "-5309611737000000000.0000000000000000000",
            "9007199254740993.000000000000000000000",
            "1.000000000000000111022302462515654042363166809082031250000",
        ];
        List<string> Expected() => inputs
            .Select(input => System.Buffers.Text.Utf8Parser.TryParse(Encoding.UTF8.GetBytes(input), out double value, out int consumed)
                ? BitConverter.DoubleToInt64Bits(value).ToString("X16", CultureInfo.InvariantCulture) + ":" +
                  consumed.ToString(CultureInfo.InvariantCulture)
                : "F")
            .ToList();
        AssertFixtureMatches(
            "Utf8ParserTies",
            inputs,
            Expected,
            "System.Buffers.Text.Utf8Parser.TryParse(Encoding.UTF8.GetBytes(Inputs[index]), out double value, out int consumed) " +
            "? BitConverter.DoubleToInt64Bits(value).ToString(\"X16\", CultureInfo.InvariantCulture) + \":\" + consumed.ToString(CultureInfo.InvariantCulture) : \"F\"");
    }

    // Compiles NumberParsingResults.cs with an entry point that computes `result` for each input and returns 0 when
    // every one equals the desktop's, or the 1-based index of the first that does not.
    private static void AssertFixtureMatches(string name, List<string> inputs, Func<List<string>> expectedOnDesktop, string result)
    {
        // NetWasm's current culture is the invariant one; the test host's need not be.
        var culture = CultureInfo.CurrentCulture;
        List<string> expected;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            expected = expectedOnDesktop();
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }

        var shared = File.ReadAllText(Path.Combine(
            TestAssets.FindRepositoryRoot(), "tests", "NetWasm.Compiler.Tests", "Correctness", "NumberParsingResults.cs"));
        var source = shared + $$"""

            public static class {{name}}Entry
            {
                private static readonly string[] Inputs =
                [
                    {{string.Join(",\n", inputs.Select(Literal))}}
                ];

                private static readonly string[] Expected =
                [
                    {{string.Join(",\n", expected.Select(Literal))}}
                ];

                public static int Run(int input)
                {
                    var cultures = NumberParsingResults.Cultures();
                    for (var index = 0; index < Inputs.Length; index++)
                    {
                        if (({{result}}) != Expected[index]) return index + 1;
                    }

                    return input;
                }
            }
            """;

        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(name, source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            $"NetWasm.Compiler.Tests.Correctness.{name}Entry",
            "Run",
            []));

        var mismatch = ExecuteWithNode(compilation.ApplicationModule, assets.Directory, 0);
        Assert.True(mismatch == 0, mismatch == 0 ? null :
            $"Input {mismatch - 1} ({inputs[mismatch - 1][..Math.Min(80, inputs[mismatch - 1].Length)]}) differs; desktop gives {expected[mismatch - 1]}.");
    }

    private static List<string> DecimalCorpus(Random random)
    {
        var inputs = new List<string>
        {
            "0", "-0", "+0", "0.0", "-0.0", "0e0", "0e999999999", "-0e-999999999", "00000000000000000000.000000000000",
            "1", "-1", "1E+0", "1e-0", ".5", "5.", "-.5", "+.5e1", "1e308", "1e309", "-1e309", "1.7976931348623157e308",
            "1.7976931348623158e308", "1.7976931348623159e308", "2.2250738585072011e-308", "2.2250738585072012e-308",
            "2.2250738585072014e-308", "4.9406564584124654e-324", "5e-324", "2.4703282292062327e-324",
            "2.4703282292062328e-324", "1e-324", "3e-324", "1e-400", "-1e-400", "1e-1000000", "1e1000000",
            "1e2147483647", "1e-2147483648", "1e2147483648", "1e99999999999999999999999", "1e-99999999999999999999999",
            "9007199254740993", "9007199254740992.5", "3.4028235e38", "3.4028236e38", "3.40282357e38", "1.4e-45",
            "7e-46", "7.006492321624085e-46", "7.006492321624086e-46", "65504", "65519.99", "65520", "6e-8", "2.98e-8",
            "2.99e-8", "0.1", "0.3", "0.30000000000000004", "1.005", "2.675", "1e23", "8.98846567431158e307",
            "Infinity", "-Infinity", "+Infinity", "infinity", "NaN", "-NaN", "nan", "∞", "", " ", "-", "+", ".",
            "e", "1e", "1e+", "e5", "1..2", "1e5.5", "1,000", "1,000.5", "1,,000", ",1000", "1 000", " 1", "1 ",
            "\t1\t", " -1.5e3 ", "1.5e3 x", "0x10", "1d", "1_000", " 1", "1\0", "1\0\0", "1e5\0", "١",
            "(1)", "1-", "$1", "1~5", "~1", "#1", "1neg", "neg1", "1dec5", "nicht", "inf", "-inf",
            "0." + new string('0', 400) + "1e400", "1" + new string('0', 400) + "e-400",
            new string('9', 20000), "0." + new string('0', 20000) + "1", "1." + new string('0', 5000) + "1",
            "-" + new string('7', 3000) + "e-3000",
        };

        // Powers of ten across the range, and exact powers of two as long decimals.
        for (var exponent = -345; exponent < 312; exponent += 3)
        {
            inputs.Add($"1e{exponent}");
            inputs.Add($"9.999999999999999e{exponent}");
        }

        for (var exponent = -1074; exponent < 1024; exponent += 61)
        {
            inputs.Add(Exact(BigInteger.One, exponent));
        }

        // Exact midpoints between neighbours, and values just above and below them.
        foreach (var (mantissaBits, exponentBits, count) in new[] { (52, 11, 120), (23, 8, 60), (10, 5, 40) })
        {
            for (var i = 0; i < count; i++)
            {
                AddMidpoint(inputs, random, mantissaBits, exponentBits);
            }
        }

        // The shortest and longer forms of random doubles and floats.
        for (var i = 0; i < 150; i++)
        {
            var value = BitConverter.Int64BitsToDouble(random.NextInt64(0, 0x7FF0000000000000));
            inputs.Add(value.ToString("R", CultureInfo.InvariantCulture));
            inputs.Add((-value).ToString("E16", CultureInfo.InvariantCulture));
            inputs.Add(value.ToString("G15", CultureInfo.InvariantCulture));
            inputs.Add(BitConverter.Int32BitsToSingle(random.Next(0, 0x7F800000)).ToString("G9", CultureInfo.InvariantCulture));
        }

        // Random digit strings with a point, an exponent, a sign, and leading or trailing zeros.
        for (var i = 0; i < 500; i++)
        {
            var length = i % 20 == 0 ? random.Next(120, 900) : i % 4 == 0 ? random.Next(20, 120) : random.Next(1, 20);
            var digits = new StringBuilder();
            if (random.Next(5) == 0) digits.Append('0', random.Next(1, 25));
            for (var d = 0; d < length; d++) digits.Append((char)('0' + random.Next(10)));
            if (random.Next(5) == 0) digits.Append('0', random.Next(1, 25));
            if (random.Next(5) != 0) digits.Insert(random.Next(digits.Length + 1), '.');
            var exponent = random.Next(4) switch
            {
                0 => "",
                1 => "e" + random.Next(-330, 312).ToString(CultureInfo.InvariantCulture),
                2 => "E+" + random.Next(0, 400).ToString(CultureInfo.InvariantCulture),
                _ => "e-" + random.Next(0, 400).ToString(CultureInfo.InvariantCulture),
            };
            var sign = random.Next(4) switch { 0 => "-", 1 => "+", _ => "" };
            inputs.Add(sign + digits + exponent);
        }

        return inputs;
    }

    private static void AddMidpoint(List<string> inputs, Random random, int mantissaBits, int exponentBits)
    {
        var total = mantissaBits + exponentBits;
        var maxExponent = (1L << exponentBits) - 1;
        long bits;
        do
        {
            bits = random.Next(4) switch
            {
                0 => random.NextInt64(0, 1L << mantissaBits),
                1 => ((maxExponent - 1) << mantissaBits) | random.NextInt64(0, 1L << mantissaBits),
                _ => random.NextInt64(0, total == 63 ? long.MaxValue : 1L << total),
            };
        }
        while (bits >> mantissaBits == maxExponent);

        // The encoding after the largest finite value is infinity's, whose value as a normal number is 2^(emax + 1):
        // the midpoint above the largest finite value is the overflow threshold.
        var (lowMantissa, lowExponent) = Decompose(bits, mantissaBits, exponentBits);
        var (highMantissa, highExponent) = Decompose(bits + 1, mantissaBits, exponentBits);
        var common = Math.Min(lowExponent, highExponent);
        var sum = (lowMantissa << (lowExponent - common)) + (highMantissa << (highExponent - common));
        var exact = Exact(sum, common - 1);
        var sign = random.Next(3) == 0 ? "-" : "";
        inputs.Add(sign + exact);
        var scientific = Scientific(exact);
        inputs.Add(sign + scientific);
        inputs.Add(sign + exact + (exact.Contains('.', StringComparison.Ordinal) ? "" : ".") + new string('0', random.Next(0, 30)) + "1");
        var (significand, exponent) = SplitScientific(exact);
        foreach (var keep in new[] { 17, 20, 25 })
        {
            if (significand.Length <= keep) continue;
            var truncated = significand[..keep];
            inputs.Add($"{sign}{truncated[0]}.{truncated[1..]}e{exponent}");
            var bumped = (BigInteger.Parse(truncated, CultureInfo.InvariantCulture) + 1).ToString(CultureInfo.InvariantCulture);
            if (bumped.Length == truncated.Length) inputs.Add($"{sign}{bumped[0]}.{bumped[1..]}e{exponent}");
        }
    }

    private static (BigInteger Mantissa, int Exponent) Decompose(long bits, int mantissaBits, int exponentBits)
    {
        var bias = (1 << (exponentBits - 1)) - 1;
        var biased = (int)(bits >> mantissaBits) & ((1 << exponentBits) - 1);
        var fraction = bits & ((1L << mantissaBits) - 1);
        return biased == 0
            ? (fraction, 1 - bias - mantissaBits)
            : (fraction | (1L << mantissaBits), biased - bias - mantissaBits);
    }

    // value * 2^exponent as an exact decimal.
    private static string Exact(BigInteger value, int exponent)
    {
        if (exponent >= 0) return (value << exponent).ToString(CultureInfo.InvariantCulture);
        var digits = (value * BigInteger.Pow(5, -exponent)).ToString(CultureInfo.InvariantCulture).PadLeft(-exponent + 1, '0');
        return digits[..^-exponent] + "." + digits[^-exponent..];
    }

    private static string Scientific(string exact)
    {
        var (significand, exponent) = SplitScientific(exact);
        return significand.Length == 1 ? $"{significand}e{exponent}" : $"{significand[0]}.{significand[1..]}e{exponent}";
    }

    // The significant digits of a plain decimal, and the power of ten of the first.
    private static (string Significand, int Exponent) SplitScientific(string plain)
    {
        var point = plain.IndexOf('.', StringComparison.Ordinal);
        var whole = point < 0 ? plain : plain[..point];
        var all = whole + (point < 0 ? "" : plain[(point + 1)..]);
        var leading = all.Length - all.TrimStart('0').Length;
        var significand = all.Trim('0');
        return (significand.Length == 0 ? "0" : significand, whole.Length - leading - 1);
    }

    private static List<string> IntegerCorpus(Random random)
    {
        var inputs = new List<string>
        {
            "", " ", "-", "+", "~5", "#5", "5~", "5-", "(5)", "--5", "-+5", "+-5", " 5", "5 ", " -5 ", "\t5\t", "5\0",
            "5\0\0", "-5\0", "\05", "0x1F", "1F", "ff", "1,000", "1.0", "1e3", "١5", "５", "-0", "+0", "-00",
            "neg5", "5neg", "-" + new string('0', 50), new string('0', 50) + "1", new string('9', 100), "-" + new string('9', 100),
            new string(' ', 40) + "7", " 7", "7 ",
        };
        var bounds = new[]
        {
            BigInteger.Zero, 9, 10, 99, 100, 127, 128, 255, 256, 32767, 32768, 65535, 65536, 999_999_999, 1_000_000_000,
            int.MaxValue, 2147483648, uint.MaxValue, 4294967296, 999_999_999_999_999_999, long.MaxValue,
            (BigInteger)long.MaxValue + 1, ulong.MaxValue, (BigInteger)ulong.MaxValue + 1, BigInteger.Pow(10, 37),
            (BigInteger)Int128.MaxValue, (BigInteger)Int128.MaxValue + 1, (BigInteger)UInt128.MaxValue,
            (BigInteger)UInt128.MaxValue + 1, BigInteger.Pow(10, 39),
        };
        foreach (var bound in bounds)
        {
            for (var delta = -1; delta <= 1; delta++)
            {
                var text = BigInteger.Max(BigInteger.Zero, bound + delta).ToString(CultureInfo.InvariantCulture);
                foreach (var prefix in new[] { "", "-", "+", "000", "-000", "~", "#" })
                {
                    inputs.Add(prefix + text);
                }
            }
        }

        const string junk = "0123456789+-~# \t,.ABCDEFabcdefx()$e";
        for (var i = 0; i < 700; i++)
        {
            var text = new StringBuilder();
            if (i % 3 == 2)
            {
                var length = random.Next(0, 15);
                for (var c = 0; c < length; c++) text.Append(junk[random.Next(junk.Length)]);
            }
            else
            {
                text.Append(random.Next(4) switch { 0 => "-", 1 => "+", _ => "" });
                var length = i % 3 == 0 ? random.Next(1, 13) : random.Next(13, 45);
                for (var c = 0; c < length; c++) text.Append((char)('0' + random.Next(10)));
            }

            inputs.Add(text.ToString());
        }

        return inputs;
    }

    private static string Literal(string value)
    {
        var builder = new StringBuilder("\"");
        foreach (var c in value)
        {
            if (c is '"' or '\\') builder.Append('\\').Append(c);
            else if (c < ' ' || c > '~') builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            else builder.Append(c);
        }

        return builder.Append('"').ToString();
    }
}
