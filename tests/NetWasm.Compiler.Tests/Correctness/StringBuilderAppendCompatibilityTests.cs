// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// StringBuilder writes an integer that is not negative straight into its current chunk, and copies a string that fits
// there without a call. Each case puts text in front so that the value lands at every position from the start of a
// chunk to past its end, and hashes the text, the length and how the text lies in chunks, which desktop's
// StringBuilder gives the same way. A value that does not fit takes the general path: that path, MaxCapacity's
// failures, the culture's negative sign, and Insert, Remove and ToString across the chunks the fast paths fill are all
// compared with desktop here.
public sealed class StringBuilderAppendCompatibilityTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void StringBuilderAppendsMatchDesktopAtEveryChunkPosition() =>
        runner.Run(new(
            "StringBuilderAppendCompatibility",
            "NetWasm.Correctness.StringBuilderAppend",
            Source,
            [0, 1, 2, 3, 4, 5, 6, 7, 8]));

    private const string Source = """
        using System;
        using System.Globalization;
        using System.Text;

        namespace NetWasm.Correctness.StringBuilderAppend;

        public sealed class Bracketing : IFormatProvider, ICustomFormatter
        {
            public object? GetFormat(Type? formatType) => formatType == typeof(ICustomFormatter) ? this : null;

            public string Format(string? format, object? arg, IFormatProvider? formatProvider) =>
                "<" + format + ":" + Convert.ToString(arg, CultureInfo.InvariantCulture) + ">";
        }

        public static class EntryPoint
        {
            public static int Run(int input) => input switch
            {
                0 => Int32AtEveryPosition(),
                1 => OtherIntegersAtEveryPosition(),
                2 => NegativeSignOfTheCulture(),
                3 => MaxCapacity(),
                4 => StringsAtEveryPosition(),
                5 => EditAcrossChunks(),
                6 => MixedAppendsAndGrowth(),
                7 => CapacityLimits(),
                _ => InterpolatedHoles(),
            };

            public static int Trace() => 0;

            private static int Int32AtEveryPosition()
            {
                var hash = 17;
                var values = new[]
                {
                    0, 1, 9, 10, 11, 99, 100, 101, 999, 1_000, 9_999, 10_000, 99_999, 100_000, 999_999,
                    1_000_000, 9_999_999, 10_000_000, 99_999_999, 100_000_000, 999_999_999, 1_000_000_000,
                    int.MaxValue - 1, int.MaxValue, -1, -9, -10, -1_000_000_000, int.MinValue + 1, int.MinValue,
                };
                foreach (var value in values)
                {
                    for (var prefix = 0; prefix <= 18; prefix++)
                    {
                        var builder = new StringBuilder(16);
                        builder.Append('p', prefix);
                        builder.Append(value).Append('|').Append(value);
                        hash = Mix(hash, builder);
                    }
                }
                return hash;
            }

            private static int OtherIntegersAtEveryPosition()
            {
                var hash = 17;
                for (var prefix = 0; prefix <= 18; prefix++)
                {
                    var builder = new StringBuilder(16);
                    builder.Append('p', prefix);
                    builder.Append(uint.MaxValue).Append(',').Append(0u).Append(',').Append(4_000_000_000u);
                    hash = Mix(hash, builder);

                    builder = new StringBuilder(16);
                    builder.Append('p', prefix);
                    builder.Append(long.MaxValue).Append(',').Append(long.MinValue).Append(',').Append(0L)
                        .Append(',').Append((long)uint.MaxValue).Append(',').Append((long)uint.MaxValue + 1)
                        .Append(',').Append(-1L).Append(',').Append(9_999_999_999L);
                    hash = Mix(hash, builder);

                    builder = new StringBuilder(16);
                    builder.Append('p', prefix);
                    builder.Append(ulong.MaxValue).Append(',').Append(0UL).Append(',').Append(10_000_000_000_000_000_000UL)
                        .Append(',').Append(9_999_999_999_999_999_999UL).Append(',').Append((ulong)uint.MaxValue)
                        .Append(',').Append((ulong)uint.MaxValue + 1);
                    hash = Mix(hash, builder);

                    builder = new StringBuilder(16);
                    builder.Append('p', prefix);
                    builder.Append(short.MaxValue).Append(short.MinValue).Append((short)0).Append((short)-1)
                        .Append(ushort.MaxValue).Append((ushort)0).Append(sbyte.MaxValue).Append(sbyte.MinValue)
                        .Append((sbyte)0).Append((sbyte)-1).Append(byte.MaxValue).Append((byte)0).Append((byte)7);
                    hash = Mix(hash, builder);
                }
                for (var value = 1UL; value <= ulong.MaxValue / 10; value *= 10)
                {
                    foreach (var near in new[] { value - 1, value, value + 1, value * 9 / 4 })
                    {
                        hash = Mix(hash, new StringBuilder().Append(near).Append((long)near).Append(-(long)near));
                        hash = Mix(hash, new StringBuilder().Append((uint)near).Append((int)near));
                    }
                }
                return hash;
            }

            private static int NegativeSignOfTheCulture()
            {
                var previous = CultureInfo.CurrentCulture;
                try
                {
                    var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                    culture.NumberFormat.NegativeSign = "~~";
                    culture.NumberFormat.PositiveSign = "#";
                    CultureInfo.CurrentCulture = culture;
                    var builder = new StringBuilder(4);
                    builder.Append(5).Append(-5).Append(0).Append(-123L).Append(123L).Append((short)-7)
                        .Append((sbyte)-8).Append(int.MinValue).Append(long.MinValue).Append(uint.MaxValue)
                        .Append(ulong.MaxValue).Append((short)7).Append((sbyte)8);
                    return Mix(17, builder);
                }
                finally
                {
                    CultureInfo.CurrentCulture = previous;
                }
            }

            private static int MaxCapacity()
            {
                var hash = 17;
                var exact = new StringBuilder(4, 4);
                exact.Append(1234);
                hash = Mix(hash, exact);

                // Too long for the builder's limit: nothing of the value goes in.
                var limited = new StringBuilder(4, 4);
                hash = Fails(hash, () => limited.Append(12345));
                hash = Fails(hash, () => limited.Append(12345UL));
                hash = Fails(hash, () => limited.Append("12345"));
                hash = Mix(hash, limited);
                limited.Append(12).Append("ab");
                hash = Fails(hash, () => limited.Append(3));
                hash = Fails(hash, () => limited.Append("c"));
                hash = Mix(hash, limited);

                // A chunk that ends past MaxCapacity, as ExpandByABlock can leave, takes values while they fit in it.
                var past = new StringBuilder(4, 6);
                past.Append("abcd").Append(56);
                hash = Mix(hash, past);
                hash = Fails(hash, () => past.Append(7));
                hash = Fails(hash, () => past.Append("x"));
                hash = Mix(hash, past);
                return hash;
            }

            private static int StringsAtEveryPosition()
            {
                var hash = 17;
                var text = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJ";
                for (var length = 0; length <= 40; length++)
                {
                    var value = text.Substring(0, length);
                    for (var prefix = 0; prefix <= 18; prefix++)
                    {
                        var builder = new StringBuilder(16);
                        builder.Append('p', prefix);
                        builder.Append(value).Append((string?)null).Append(value);
                        hash = Mix(hash, builder);
                    }
                }
                var surrogates = new StringBuilder(1).Append("😀").Append("é").Append("\ud83d");
                return Mix(hash, surrogates);
            }

            private static int EditAcrossChunks()
            {
                var hash = 17;
                var builder = new StringBuilder(8);
                for (var index = 0; index < 60; index++)
                {
                    builder.Append(index).Append("-").Append("item").Append((uint)index * 31);
                }
                var expected = builder.ToString();
                hash = Mix(hash, builder);
                hash = Mix(hash, builder.ToString(5, 300));
                hash = Mix(hash, builder.ToString(0, builder.Length));

                builder.Insert(0, "[start]").Insert(16, 12345).Insert(builder.Length / 2, "middle")
                    .Insert(builder.Length, "end").Insert(7, 'c');
                expected = expected.Insert(0, "[start]");
                expected = expected.Insert(16, "12345");
                expected = expected.Insert(expected.Length / 2, "middle");
                expected = expected + "end";
                expected = expected.Insert(7, "c");
                hash = Mix(hash, builder);
                hash = hash * 31 + (builder.ToString() == expected ? 1 : 0);

                builder.Remove(3, 40).Remove(builder.Length / 3, builder.Length / 3).Remove(builder.Length - 5, 5);
                hash = Mix(hash, builder);
                builder.Replace("item", "it").Replace('-', '+');
                hash = Mix(hash, builder);
                for (var index = 0; index < builder.Length; index += 37)
                {
                    hash = hash * 31 + builder[index];
                }
                builder.Length = 50;
                builder.Append(77).Append("tail");
                hash = Mix(hash, builder);
                builder.Length = 0;
                builder.Append(88).Append("again");
                return Mix(hash, builder);
            }

            private static int MixedAppendsAndGrowth()
            {
                var hash = 17;
                var builder = new StringBuilder();
                for (var round = 0; round < 5; round++)
                {
                    builder.Clear();
                    for (var index = 0; index < 400; index++)
                    {
                        builder.Append("w").Append(index).Append(", ").Append((long)index * index).Append(';');
                        builder.Append((object)index).Append($"<{index}>");
                    }
                    builder.AppendFormat("{0}:{1}", round, builder.Length);
                    hash = Mix(hash, builder);
                }
                return hash;
            }

            private static int CapacityLimits()
            {
                var hash = 17;
                hash = Fails(hash, () => new StringBuilder(-1));
                hash = Fails(hash, () => new StringBuilder(5, 4));
                hash = Fails(hash, () => new StringBuilder(0, 0));
                var builder = new StringBuilder(2, 10);
                builder.Append(123456789);
                hash = Fails(hash, () => builder.Append(10));
                hash = Fails(hash, () => builder.Append(1_000_000_000L));
                hash = Fails(hash, () => builder.Append(new string('z', int.MaxValue / 1024)));
                hash = Fails(hash, () => builder.Capacity = 11);
                hash = Fails(hash, () => builder.EnsureCapacity(-1));
                hash = Fails(hash, () => builder.Append('x', -1));
                hash = Fails(hash, () => builder.Append("abc", 2, 2));
                hash = Fails(hash, () => builder.Append("abc", -1, 1));
                return Mix(hash, builder);
            }

            private static int InterpolatedHoles()
            {
                var hash = 17;
                var values = new[] { 0L, 7L, 42L, 99L, 100L, 12_345L, 999_999_999L, 1_000_000_000L, int.MaxValue,
                    uint.MaxValue, (long)uint.MaxValue + 1, 99_999_999_999L, long.MaxValue, -1L, -42L, int.MinValue,
                    long.MinValue };
                foreach (var value in values)
                {
                    for (var prefix = 0; prefix <= 18; prefix++)
                    {
                        var builder = new StringBuilder(16);
                        builder.Append('p', prefix);
                        builder.Append($"[{(int)value}|{value}|{(uint)value}|{(ulong)value}]");
                        hash = Mix(hash, builder);
                    }
                }

                var previous = CultureInfo.CurrentCulture;
                try
                {
                    var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                    culture.NumberFormat.NegativeSign = "~~";
                    CultureInfo.CurrentCulture = culture;
                    var builder = new StringBuilder(4);
                    builder.Append($"{5}{-5}{7L}{-7L}{int.MinValue}{long.MinValue}{3u}{4UL}");
                    hash = Mix(hash, builder);
                    var provided = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                    provided.NumberFormat.NegativeSign = "minus";
                    builder.Append(provided, $"{8}{-8}{9L}{-9L}");
                    hash = Mix(hash, builder);
                }
                finally
                {
                    CultureInfo.CurrentCulture = previous;
                }

                // A custom formatter sees every hole, including the integers the fast path would otherwise take.
                var custom = new StringBuilder();
                custom.Append(new Bracketing(), $"{1}{2L}{3u}{4UL}{-5}");
                hash = Mix(hash, custom);

                // Alignment and formats keep the general path.
                var shaped = new StringBuilder();
                shaped.Append($"[{12,5}|{12,-5}|{255:X4}|{3L:D6}|{7u,3}|{8UL:N0}]");
                return Mix(hash, shaped);
            }

            private static int Fails(int hash, Action action)
            {
                try
                {
                    action();
                    return hash * 31 + 1;
                }
                catch (ArgumentOutOfRangeException)
                {
                    return hash * 31 + 2;
                }
                catch (ArgumentException)
                {
                    return hash * 31 + 3;
                }
                catch (OutOfMemoryException)
                {
                    return hash * 31 + 4;
                }
            }

            private static int Mix(int hash, StringBuilder builder)
            {
                var chunks = 0;
                foreach (var chunk in builder.GetChunks())
                {
                    chunks++;
                    hash = hash * 31 + chunk.Length;
                }
                hash = hash * 31 + chunks;
                hash = hash * 31 + builder.Length;
                return Mix(hash, builder.ToString());
            }

            private static int Mix(int hash, string value)
            {
                foreach (var character in value)
                {
                    hash = hash * 31 + character;
                }
                return hash * 31 + value.Length;
            }
        }
        """;
}
