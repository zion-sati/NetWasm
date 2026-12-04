// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Number parsing fails with desktop .NET's exceptions and messages: upstream's ThrowFormatException names the input
// ("The input string '12x' was not in a correct format."), decoding UTF-8 input and falling back to the message without
// the value when the bytes are not valid UTF-8, for the integer, floating-point, decimal and IEEE decimal parsers and
// Convert; overflow keeps each type's own message.
public sealed class ParseFailureMessageCompilationTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ParseFailuresCarryDesktopMessages() =>
        runner.Run(new("ParseFailureMessages", "ParseFailureMessages", Source, [0, 1, 7, 42])
        {
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended),
        });

    private const string Source = """
        using System;
        using System.Globalization;
        using System.Numerics;
        using System.Text;

        namespace ParseFailureMessages;

        public static class EntryPoint
        {
            private static int Hash(string text)
            {
                var hash = 17;
                foreach (var character in text) hash = hash * 31 + character;
                return hash;
            }

            private static int Mix(int hash, int value) => hash * 31 + value;

            private static int Thrown(Func<object?> action)
            {
                try
                {
                    var value = action();
                    return value is null ? 11 : Hash(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");
                }
                catch (Exception exception)
                {
                    var kind = exception switch
                    {
                        ArgumentException => 4,
                        OverflowException => 5,
                        FormatException => 6,
                        _ => 9,
                    };
                    return kind * 1000003 + Hash(exception.Message);
                }
            }

            public static int Run(int input)
            {
                var invariant = CultureInfo.InvariantCulture;
                var digits = input.ToString(invariant);
                var bad = digits + "x";
                var huge = "9" + new string('9', 20 + input % 3);
                var badUtf8 = Encoding.UTF8.GetBytes(bad);
                var accentedUtf8 = Encoding.UTF8.GetBytes("é" + digits);
                byte[] invalidUtf8 = [(byte)'1', 0xFF, (byte)('0' + input % 10)];

                var hash = 17;
                hash = Mix(hash, Thrown(() => int.Parse(bad, invariant)));
                hash = Mix(hash, Thrown(() => int.Parse("", invariant)));
                hash = Mix(hash, Thrown(() => int.Parse("  ", invariant)));
                hash = Mix(hash, Thrown(() => int.Parse("١٢" + digits, invariant)));
                hash = Mix(hash, Thrown(() => int.Parse(huge, invariant)));
                hash = Mix(hash, Thrown(() => uint.Parse("-1" + digits, invariant)));
                hash = Mix(hash, Thrown(() => byte.Parse(digits + "000", invariant)));
                hash = Mix(hash, Thrown(() => int.Parse(bad, NumberStyles.HexNumber, invariant)));
                hash = Mix(hash, Thrown(() => long.Parse(bad.AsSpan(), NumberStyles.Integer, invariant)));
                hash = Mix(hash, Thrown(() => long.Parse(badUtf8, invariant)));
                hash = Mix(hash, Thrown(() => long.Parse(accentedUtf8, invariant)));
                hash = Mix(hash, Thrown(() => int.Parse(invalidUtf8, invariant)));
                hash = Mix(hash, Thrown(() => Convert.ToInt32(bad, invariant)));
                hash = Mix(hash, Thrown(() => Convert.ToInt32(huge, invariant)));

                hash = Mix(hash, Thrown(() => double.Parse(digits + ".5.5", invariant)));
                hash = Mix(hash, Thrown(() => double.Parse("", invariant)));
                hash = Mix(hash, Thrown(() => double.Parse(badUtf8, invariant)));
                hash = Mix(hash, Thrown(() => double.Parse(invalidUtf8, invariant)));
                hash = Mix(hash, Thrown(() => float.Parse(bad.AsSpan(), NumberStyles.Float, invariant)));
                hash = Mix(hash, Thrown(() => float.Parse(accentedUtf8, invariant)));
                hash = Mix(hash, Thrown(() => Convert.ToDouble(bad, invariant)));

                hash = Mix(hash, Thrown(() => decimal.Parse(bad, invariant)));
                hash = Mix(hash, Thrown(() => decimal.Parse(huge + huge, invariant)));
                hash = Mix(hash, Thrown(() => decimal.Parse(badUtf8, invariant)));
                hash = Mix(hash, Thrown(() => decimal.Parse(invalidUtf8, invariant)));
                hash = Mix(hash, Thrown(() => Convert.ToDecimal(bad, invariant)));
                hash = Mix(hash, Thrown(() => Decimal64.Parse(bad, invariant)));
                hash = Mix(hash, Thrown(() => Decimal128.Parse(invalidUtf8, invariant)));
                hash = Mix(hash, Thrown(() => Decimal32.Parse(accentedUtf8, invariant)));

                hash = Mix(hash, Thrown(() => int.Parse(digits, invariant)));
                hash = Mix(hash, Thrown(() => long.Parse(Encoding.UTF8.GetBytes(digits), invariant)));
                hash = Mix(hash, Thrown(() => double.Parse(digits + ".25", invariant)));
                hash = Mix(hash, Thrown(() => decimal.Parse(digits + ".125", invariant)));
                return hash;
            }
        }
        """;
}
