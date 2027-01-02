// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// A constrained call to a static virtual method that the type does not implement runs the interface's default
// implementation (ECMA-335 II.12.2). The resolver once fell back to an overload with the same stack kinds instead, so
// INumberBase's default TryParse(ReadOnlySpan<byte>, ...) ran Decimal32's TryParse(ReadOnlySpan<char>, ...) over the
// UTF-8 bytes and failed (System.Text.Json's IEEE decimal converters). Overloads here differ only in a span's or an
// array's element type.
public sealed class StaticVirtualDefaultImplementationCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void DefaultImplementationsRunWhereTheTypeHasNone() =>
        runner.Run(new(
            "StaticVirtualDefaultImplementationCorpus",
            "NetWasm.Correctness.StaticVirtualDefaults",
            Source,
            [0, 1, 2, 3])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ExpectedReturnValue = 100,
        });

    // An interface that derives from another gives its static virtual methods bodies of its own, abstract ones too, and the
    // most specific runs; a class's come from its bases. The resolver once looked at the type and the interface that
    // declares the method only, so such a body was passed over for that interface's own, or the build failed.
    [Fact]
    public void TheMostSpecificImplementationRuns() =>
        runner.Run(new(
            "StaticVirtualOverrideCorpus",
            "NetWasm.Correctness.StaticVirtualOverrides",
            Overrides,
            [.. Enumerable.Range(0, 21)])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Overrides = """
        using System;

        namespace NetWasm.Correctness.StaticVirtualOverrides;

        // The corpus programs have no table of type names.
        public static class Names
        {
            public static string Of<T>() =>
                typeof(T) == typeof(int) ? "Int32" : typeof(T) == typeof(long) ? "Int64" : typeof(T) == typeof(string) ? "String" :
                typeof(T) == typeof(int[]) ? "Int32[]" : typeof(T) == typeof(byte[]) ? "Byte[]" : "other";
        }

        public interface IA
        {
            static abstract int Abstract();
            static virtual int Default() => 1;
            static virtual int Property => 10;
            static virtual int Generic<U>() => 100;
        }

        public interface IB : IA
        {
            static int IA.Abstract() => 2;
            static int IA.Default() => 2;
            static int IA.Property => 20;
            static int IA.Generic<U>() => 200 + Names.Of<U>().Length;
        }

        public interface IC : IB
        {
            static int IA.Default() => 3;
            static int IA.Abstract() => 3;
        }

        public struct InB : IB { }
        public struct InC : IC { }

        public struct Own : IC
        {
            public static int Abstract() => 4;
            static int IA.Default() => 5;
        }

        // Its own static methods of the names are not public, so they are not the interface's.
        public struct Hides : IB
        {
            private static int Default() => 60;
            internal static int Abstract() => 61;
            public static int Read() => Default() + Abstract();
        }

        public class Base : IB { }
        public class Derived : Base { }

        public class Implements : IA
        {
            public static int Abstract() => 7;
            public static int Default() => 8;
            static int IA.Property => 9;
        }

        // It does not implement the interface again, so its new method is not the interface's; Again's is.
        public class Inherits : Implements { public new static int Default() => 80; }
        public class Again : Implements, IA { public new static int Default() => 81; }

        public interface IG<T>
        {
            static abstract string Name();
            static virtual string Both(T value) => $"{Names.Of<T>()}:{(value is Array ? "array" : value)}";
        }

        public interface IH<T> : IG<T> { static string IG<T>.Name() => "H" + Names.Of<T>(); }

        public interface IP<T, U> : IG<U>
        {
            static string IG<U>.Name() => Names.Of<T>() + Names.Of<U>();
            static string IG<U>.Both(U value) => $"P{Names.Of<T>()}{value}";
        }

        public struct H : IH<int> { }
        public struct H2<T> : IH<T[]> { }
        public struct P : IP<long, int> { }
        public class GenericBase<T> : IG<T> { public static string Name() => "G" + Names.Of<T>(); }
        public class OverGeneric : GenericBase<string> { }
        public class OverGeneric2<T> : GenericBase<T[]> { }

        public interface IV<out T>
        {
            static abstract int Which();
            static virtual int Other() => 1;
        }

        public interface IW : IV<string>
        {
            static int IV<string>.Which() => 2;
            static int IV<string>.Other() => 3;
        }

        public struct W : IW { }
        public class VBase : IV<object> { static int IV<object>.Which() => 4; }
        // Through IV<object> too, the derived class's variant implementation comes before its base's exact one.
        public class VDerived : VBase, IV<string> { static int IV<string>.Which() => 5; }

        public interface IOp<T> where T : IOp<T>
        {
            static abstract T Make(int value);
            int Value { get; }
            static virtual T operator +(T a, T b) => T.Make(a.Value + b.Value);
        }

        public interface IOp2<T> : IOp<T> where T : IOp2<T>
        {
            static T IOp<T>.operator +(T a, T b) => T.Make(a.Value * b.Value);
        }

        public readonly struct Sum(int value) : IOp<Sum>
        {
            public int Value => value;
            public static Sum Make(int value) => new(value);
        }

        public readonly struct Product(int value) : IOp2<Product>
        {
            public int Value => value;
            public static Product Make(int value) => new(value);
        }

        public static class EntryPoint
        {
            private static string All<T>() where T : IA
            {
                Func<int> function = T.Default;
                return $"{T.Abstract()} {T.Default()} {T.Property} {T.Generic<string>()} {function()}";
            }

            private static string Named<T, U>(U value) where T : IG<U> => $"{T.Name()} {T.Both(value)}";
            private static string Which<T, U>() where T : IV<U> => $"{T.Which()} {T.Other()}";
            private static string Add<T>(int a, int b) where T : IOp<T> => $"{(T.Make(a) + T.Make(b)).Value}";

            private static string Answer(int input) => input switch
            {
                0 => All<InB>(),
                1 => All<InC>(),
                2 => All<Own>(),
                3 => All<Hides>() + Hides.Read(),
                4 => All<Base>(),
                5 => All<Derived>(),
                6 => All<Implements>(),
                7 => All<Inherits>(),
                8 => All<Again>(),
                9 => Named<H, int>(1),
                10 => Named<H2<byte>, byte[]>([1]),
                11 => Named<P, int>(2),
                12 => Named<OverGeneric, string>("s"),
                13 => Named<OverGeneric2<int>, int[]>([1]),
                14 => Which<W, string>(),
                15 => Which<W, object>(),
                16 => Which<VBase, object>(),
                17 => Which<VDerived, object>(),
                18 => Which<VDerived, string>(),
                19 => Add<Sum>(3, 4),
                _ => Add<Product>(3, 4),
            };

            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                foreach (var letter in Answer(input)) hash = unchecked(hash * 31 + letter);
                return hash;
            }
        }
        """;

    private const string Source = """
        using System;
        using System.Globalization;
        using System.Numerics;
        using System.Text.Unicode;

        namespace NetWasm.Correctness.StaticVirtualDefaults;

        public interface ISpanParser<T> where T : ISpanParser<T>
        {
            static abstract int Parse(ReadOnlySpan<char> text);

            static virtual int Parse(ReadOnlySpan<byte> utf8)
            {
                Span<char> chars = stackalloc char[32];
                Utf8.ToUtf16(utf8, chars, out _, out var written);
                return T.Parse(chars.Slice(0, written)) + 1000;
            }

            static abstract int Count(int[] values);

            static virtual int Count(long[] values) => values.Length * 10;
        }

        public struct Defaulted : ISpanParser<Defaulted>
        {
            public static int Parse(ReadOnlySpan<char> text) => text.Length == 4 && text[0] == '1' && text[3] == '5' ? 1 : -1;
            public static int Count(int[] values) => values.Length;
        }

        public sealed class Overriding : ISpanParser<Overriding>
        {
            public static int Parse(ReadOnlySpan<char> text) => 2;
            public static int Parse(ReadOnlySpan<byte> utf8) => utf8.Length * 100;
            public static int Count(int[] values) => -1;
            public static int Count(long[] values) => values.Length * 3;
        }

        public static class EntryPoint
        {
            private static int ParseBytes<T>(ReadOnlySpan<byte> utf8) where T : ISpanParser<T> => T.Parse(utf8);
            private static int CountLongs<T>(long[] values) where T : ISpanParser<T> => T.Count(values);

            private static bool TryParseUtf8<T>(ReadOnlySpan<byte> utf8, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out T value) where T : INumberBase<T> =>
                T.TryParse(utf8, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value);

            private static T ParseUtf8<T>(ReadOnlySpan<byte> utf8) where T : INumberBase<T> =>
                T.Parse(utf8, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture);

            public static int Run(int input) => input switch
            {
                0 => Custom(),
                1 => Decimals(),
                2 => DirectImplementations(),
                3 => Failures(),
                _ => -1,
            };

            public static int Trace() => 0;

            private static int Custom()
            {
                if (ParseBytes<Defaulted>("1.25"u8) != 1001) return 1;
                if (ParseBytes<Overriding>("1.25"u8) != 400) return 2;
                if (CountLongs<Defaulted>(new long[] { 1, 2, 3 }) != 30) return 3;
                if (CountLongs<Overriding>(new long[] { 1, 2, 3 }) != 9) return 4;
                return 100;
            }

            private static int Decimals()
            {
                if (!TryParseUtf8<Decimal32>("1.25"u8, out var d32) || d32 != Decimal32.Parse("1.25", CultureInfo.InvariantCulture)) return 1;
                if (!TryParseUtf8<Decimal64>("-0.001"u8, out var d64) || d64 != Decimal64.Parse("-0.001", CultureInfo.InvariantCulture)) return 2;
                if (!TryParseUtf8<Decimal128>("12345678901234567890.5"u8, out var d128) ||
                    d128 != Decimal128.Parse("12345678901234567890.5", CultureInfo.InvariantCulture)) return 3;
                if (ParseUtf8<Decimal64>("2.5"u8) != Decimal64.Parse("2.5", CultureInfo.InvariantCulture)) return 4;
                return 100;
            }

            private static int DirectImplementations()
            {
                if (!TryParseUtf8<int>("1,234"u8, out var i) || i != 1234) return 1;
                if (!TryParseUtf8<double>("1.5"u8, out var d) || d != 1.5) return 2;
                if (!TryParseUtf8<Half>("0.5"u8, out var h) || (float)h != 0.5f) return 3;
                if (!TryParseUtf8<Int128>("-7"u8, out var big) || big != -7) return 4;
                return 100;
            }

            private static int Failures()
            {
                if (TryParseUtf8<Decimal32>("1.2.5"u8, out _)) return 1;
                if (TryParseUtf8<Decimal64>(new byte[] { 0xFF, 0x31 }, out _)) return 2;
                try
                {
                    ParseUtf8<Decimal32>("abc"u8);
                    return 3;
                }
                catch (FormatException)
                {
                }
                return 100;
            }
        }
        """;
}
