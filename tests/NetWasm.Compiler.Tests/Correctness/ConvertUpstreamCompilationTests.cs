// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// System.Convert, re-ported whole from dotnet/runtime with ParseNumbers, behaves as desktop .NET's: ChangeType across
// type codes, DBNull and null, the numeric conversions' rounding and overflow, strings in bases 2, 8 and 16, Base64 with
// and without line breaks, the hex strings and the Try forms, with desktop's exceptions and messages.
public sealed class ConvertUpstreamCompilationTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ConvertBehavesAsDesktop() =>
        runner.Run(new("ConvertUpstream", "ConvertUpstream", Source, [0, 1, 7, 255])
        {
            ExposesLegacyTrace = false,
            // ChangeType formats through IConvertible, which reaches DateTime's local time zone and its WASI reads.
            PlatformWorld = true,
            Matrix = new(CorpusMatrixProfile.Extended),
        });

    private const string Source = """
        using System;
        using System.Globalization;

        namespace ConvertUpstream;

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
                        ArgumentNullException => 2,
                        ArgumentOutOfRangeException => 3,
                        ArgumentException => 4,
                        OverflowException => 5,
                        FormatException => 6,
                        InvalidCastException => 7,
                        _ => 9,
                    };
                    return kind * 1000003 + Hash(exception.Message);
                }
            }

            private static int ChangeTypes(int input)
            {
                var invariant = CultureInfo.InvariantCulture;
                var hash = Thrown(() => Convert.ChangeType(input, TypeCode.Double, invariant));
                hash = Mix(hash, Thrown(() => Convert.ChangeType(input.ToString(invariant), typeof(long), invariant)));
                hash = Mix(hash, Thrown(() => Convert.ChangeType(input + 0.5, typeof(int), invariant)));
                hash = Mix(hash, Thrown(() => Convert.ChangeType("true", TypeCode.Boolean, invariant)));
                hash = Mix(hash, Thrown(() => Convert.ChangeType(null, typeof(int))));
                hash = Mix(hash, Thrown(() => Convert.ChangeType(null, typeof(string))));
                hash = Mix(hash, Thrown(() => Convert.ChangeType(input, TypeCode.DBNull)));
                hash = Mix(hash, Thrown(() => Convert.ChangeType(input, TypeCode.Empty)));
                hash = Mix(hash, Thrown(() => Convert.ChangeType(input, (TypeCode)17)));
                hash = Mix(hash, Thrown(() => Convert.ChangeType(new object(), typeof(int))));
                hash = Mix(hash, Thrown(() => Convert.ChangeType(DBNull.Value, typeof(int))));
                hash = Mix(hash, (int)Convert.GetTypeCode(input) + 100 * (int)Convert.GetTypeCode(null) + 1000 * (int)Convert.GetTypeCode(DBNull.Value));
                hash = Mix(hash, (Convert.IsDBNull(DBNull.Value) ? 1 : 0) + (Convert.IsDBNull(null) ? 2 : 0) + (Convert.DBNull == DBNull.Value ? 4 : 0));
                return hash;
            }

            private static int Numbers(int input)
            {
                var invariant = CultureInfo.InvariantCulture;
                var hash = Convert.ToInt32(input + 0.5) + Convert.ToInt32(input + 1.5) * 3 + Convert.ToInt32(-input - 0.5) * 7;
                hash = Mix(hash, Convert.ToByte(input % 256) + Convert.ToInt16((short)-input) + (int)Convert.ToUInt32((uint)input));
                hash = Mix(hash, Thrown(() => Convert.ToByte(input + 256)));
                hash = Mix(hash, Thrown(() => Convert.ToUInt32(-1 - input)));
                hash = Mix(hash, Thrown(() => Convert.ToInt32(double.NaN)));
                hash = Mix(hash, Thrown(() => Convert.ToInt32("12x", invariant)));
                hash = Mix(hash, Thrown(() => Convert.ToInt32((string?)null, invariant)));
                hash = Mix(hash, Thrown(() => Convert.ToBoolean("maybe")));
                hash = Mix(hash, Thrown(() => Convert.ToChar(input + 65)));
                hash = Mix(hash, Thrown(() => Convert.ToChar(-1)));
                hash = Mix(hash, Thrown(() => Convert.ToDecimal(input + 0.125)));
                hash = Mix(hash, Thrown(() => Convert.ToDouble((decimal)input / 3)));
                hash = Mix(hash, Thrown(() => Convert.ToSingle(input.ToString(invariant) + ".5", invariant)));
                hash = Mix(hash, Thrown(() => { Convert.ToDateTime(input); return null; }));
                hash = Mix(hash, Thrown(() => Convert.ToString(input * 1.5, invariant)));
                hash = Mix(hash, Thrown(() => Convert.ToString(input > 1, invariant)));
                return hash;
            }

            private static int Bases(int input)
            {
                var hash = Hash(Convert.ToString(input, 2) + "|" + Convert.ToString(input, 8) + "|" + Convert.ToString(-input, 16));
                hash = Mix(hash, Hash(Convert.ToString((long)-input, 2) + Convert.ToString((short)-input, 16) + Convert.ToString((byte)input, 2)));
                hash = Mix(hash, Convert.ToInt32("ff", 16) + Convert.ToInt32("0x1F", 16) + Convert.ToInt32("-17", 10) + Convert.ToInt32("777", 8));
                hash = Mix(hash, (int)Convert.ToInt64("1111111111111111111111111111111111111111111111111111111111111111", 2));
                hash = Mix(hash, Convert.ToByte("FF", 16) + Convert.ToSByte("80", 16) + Convert.ToUInt16("ffff", 16));
                hash = Mix(hash, Thrown(() => Convert.ToInt32("12", 3)));
                hash = Mix(hash, Thrown(() => Convert.ToInt32("", 16)));
                hash = Mix(hash, Thrown(() => Convert.ToInt32("-1", 16)));
                hash = Mix(hash, Thrown(() => Convert.ToInt32("1z", 16)));
                hash = Mix(hash, Thrown(() => Convert.ToByte("100", 16)));
                hash = Mix(hash, Thrown(() => Convert.ToInt32("100000000", 16)));
                hash = Mix(hash, Thrown(() => Convert.ToString(input, 7)));
                return hash;
            }

            private static int Base64(int input)
            {
                var bytes = new byte[60 + input % 7];
                for (var index = 0; index < bytes.Length; index++) bytes[index] = (byte)(index * 37 + input);
                var text = Convert.ToBase64String(bytes);
                var lines = Convert.ToBase64String(bytes, Base64FormattingOptions.InsertLineBreaks);
                var hash = Hash(text) + Hash(lines) * 3;
                hash = Mix(hash, Hash(Convert.ToBase64String(bytes, 3, 10)) + Hash(Convert.ToBase64String(bytes.AsSpan(1, 5))));
                var back = Convert.FromBase64String(lines);
                hash = Mix(hash, back.Length + back[^1]);
                var chars = new char[200];
                hash = Mix(hash, (Convert.TryToBase64Chars(bytes, chars, out var written) ? written : -1) + (Convert.TryToBase64Chars(bytes, new char[4], out var none) ? 1000 : none));
                var decoded = new byte[100];
                hash = Mix(hash, Convert.TryFromBase64String(text, decoded, out var length) ? length : -1);
                hash = Mix(hash, Convert.TryFromBase64String("abc", decoded, out length) ? length : -1);
                hash = Mix(hash, Convert.TryFromBase64Chars(" QUJD\r\nRA== ".AsSpan(), decoded, out length) ? length * 1000 + decoded[3] : -1);
                hash = Mix(hash, Thrown(() => Convert.FromBase64String("abc")));
                hash = Mix(hash, Thrown(() => Convert.FromBase64String("ab!d")));
                hash = Mix(hash, Thrown(() => Convert.ToBase64String(bytes, (Base64FormattingOptions)5)));
                hash = Mix(hash, Thrown(() => Convert.ToBase64String(bytes, 50, 20)));
                hash = Mix(hash, Hash(Convert.ToBase64String([])) + Convert.FromBase64CharArray("QUJD".ToCharArray(), 0, 4).Length);
                return hash;
            }

            private static int Hex(int input)
            {
                var bytes = new byte[] { (byte)input, 0xAB, 0x01, (byte)(255 - input) };
                var hash = Hash(Convert.ToHexString(bytes)) + Hash(Convert.ToHexStringLower(bytes)) * 3 + Hash(Convert.ToHexString(bytes, 1, 2));
                var back = Convert.FromHexString("0a" + Convert.ToHexString(bytes));
                hash = Mix(hash, back.Length * 1000 + back[0] + back[^1]);
                var destination = new byte[3];
                hash = Mix(hash, (int)Convert.FromHexString("AbCd", destination, out var consumed, out var written) * 100 + consumed * 10 + written);
                hash = Mix(hash, (int)Convert.FromHexString("ABC", destination, out consumed, out written) * 100 + consumed * 10 + written);
                hash = Mix(hash, (int)Convert.FromHexString("ZZ", destination, out consumed, out written) * 100 + consumed * 10 + written);
                var chars = new char[6];
                hash = Mix(hash, (Convert.TryToHexString(bytes, chars, out var count) ? 1 : 0) * 100 + count);
                hash = Mix(hash, Thrown(() => Convert.FromHexString("ABC")));
                hash = Mix(hash, Thrown(() => Convert.FromHexString("GG")));
                return hash;
            }

            public static int Run(int input)
            {
                var hash = ChangeTypes(input);
                hash = Mix(hash, Numbers(input));
                hash = Mix(hash, Bases(input));
                hash = Mix(hash, Base64(input));
                hash = Mix(hash, Hex(input));
                return hash;
            }
        }
        """;
}
