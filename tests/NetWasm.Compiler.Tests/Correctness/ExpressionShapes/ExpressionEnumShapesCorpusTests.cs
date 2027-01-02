// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// Enums in expression trees: equality without an operator method, lifted as C# lifts it, and conversions between an enum,
// its nullable form, other enums and the numeric types, checked and unchecked. C# compares enums through such conversions.
public sealed class ExpressionEnumShapesCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void EnumsCompareAndConvertAsOnDesktop() => runner.Run(ExpressionShapesFixture.Create("Enums", Cases));

    private const string Cases = """
            public enum Color { Red, Green, Blue = 300, Dark = -5 }
            public enum Tiny : byte { A = 1, B = 2, Top = 255 }
            public enum Signed : sbyte { Low = -3, High = 100 }
            public enum Short : short { Low = -300, High = 300 }
            public enum UShort : ushort { X = 65535 }
            public enum UInt : uint { X = 4000000000 }
            public enum Long : long { X = 1L << 40, Min = long.MinValue }
            public enum ULong : ulong { X = ulong.MaxValue }
            public sealed class Item { public Color Color; public Color? Maybe; public Tiny Tiny { get; set; } }

            private static object[] Pair<T>(T a, T b) => new object[]
            {
                Tree.Run<bool>(Expression.Equal(Tree.Const<T>(a), Tree.Const<T>(b))),
                Tree.Run<bool>(Expression.NotEqual(Tree.Const<T>(a), Tree.Const<T>(b))),
                Tree.Run<bool>(Expression.Equal(Tree.Const<T>(a), Tree.Const<T>(a))),
            };
            private static object[] Lifted<T>(T? a, T? b) where T : struct => new object[]
            {
                Tree.Run<bool>(Expression.Equal(Tree.Const<T?>(a), Tree.Const<T?>(b))),
                Tree.Run<bool>(Expression.NotEqual(Tree.Const<T?>(a), Tree.Const<T?>(b))),
                Tree.Run<bool?>(Expression.Equal(Tree.Const<T?>(a), Tree.Const<T?>(b), true, null)),
                Tree.Run<bool?>(Expression.NotEqual(Tree.Const<T?>(a), Tree.Const<T?>(b), true, null)),
            };
            private static object To<T, U>(T value) => Tree.Run<U>(Expression.Convert(Tree.Const<T>(value), typeof(U)));
            private static object Checked<T, U>(T value) => Tree.Run<U>(Expression.ConvertChecked(Tree.Const<T>(value), typeof(U)));

            public static object EqualInt() => Pair(Color.Red, Color.Dark);
            public static object EqualByte() => Pair(Tiny.A, Tiny.Top);
            public static object EqualSByte() => Pair(Signed.Low, Signed.High);
            public static object EqualShort() => Pair(Short.Low, Short.High);
            public static object EqualUShort() => Pair(UShort.X, (UShort)0);
            public static object EqualUInt() => Pair(UInt.X, (UInt)1);
            public static object EqualLong() => Pair(Long.X, Long.Min);
            public static object EqualULong() => Pair(ULong.X, (ULong)0);
            public static object EqualUnnamed() => Pair((Color)77, (Color)77);
            public static object LiftedSame() => Lifted<Color>(Color.Blue, Color.Blue);
            public static object LiftedDifferent() => Lifted<Color>(Color.Blue, Color.Red);
            public static object LiftedLeftNull() => Lifted<Color>(null, Color.Red);
            public static object LiftedRightNull() => Lifted<Long>(Long.X, null);
            public static object LiftedBothNull() => Lifted<Tiny>(null, null);
            public static object EqualDifferentEnums() => Tree.Run<bool>(Expression.Equal(Tree.Const(Color.Red), Tree.Const(Tiny.A)));
            public static object EqualEnumAndInt() => Tree.Run<bool>(Expression.Equal(Tree.Const(Color.Red), Tree.Const(0)));
            public static object EqualToNullConstant() =>
                Tree.Run<bool>(Expression.Equal(Tree.Const<Color?>(Color.Red), Expression.Constant(null, typeof(Color?))));

            public static object CSharpField()
            {
                Expression<Func<Item, bool>> test = item => item.Color == Color.Green;
                var run = test.Compile();
                return new object[] { run(new Item { Color = Color.Green }), run(new Item()) };
            }
            public static object CSharpProperty()
            {
                Expression<Func<Item, bool>> test = item => item.Tiny != Tiny.B;
                var run = test.Compile();
                return new object[] { run(new Item { Tiny = Tiny.B }), run(new Item()) };
            }
            public static object CSharpNullable()
            {
                Expression<Func<Item, bool>> test = item => item.Maybe == Color.Blue;
                var run = test.Compile();
                return new object[] { run(new Item { Maybe = Color.Blue }), run(new Item { Maybe = Color.Red }), run(new Item()) };
            }
            public static object CSharpOrdering()
            {
                Expression<Func<Item, bool>> test = item => item.Color > Color.Red;
                var run = test.Compile();
                return new object[] { run(new Item { Color = Color.Dark }), run(new Item { Color = Color.Blue }) };
            }
            public static object CSharpFlags()
            {
                Expression<Func<Tiny, Tiny, Tiny>> or = (a, b) => a | b;
                return or.Compile()(Tiny.A, Tiny.B);
            }
            public static object CSharpCaptured()
            {
                var wanted = Color.Dark;
                Expression<Func<Item, bool>> test = item => item.Color == wanted;
                return test.Compile()(new Item { Color = Color.Dark });
            }

            public static object ToUnderlying() => new object[]
            {
                To<Color, int>(Color.Dark), To<Tiny, byte>(Tiny.Top), To<Signed, sbyte>(Signed.Low), To<Short, short>(Short.Low),
                To<UShort, ushort>(UShort.X), To<UInt, uint>(UInt.X), To<Long, long>(Long.Min), To<ULong, ulong>(ULong.X),
            };
            public static object FromUnderlying() => new object[]
            {
                To<int, Color>(-5), To<byte, Tiny>(255), To<sbyte, Signed>(-3), To<short, Short>(300), To<ushort, UShort>(65535),
                To<uint, UInt>(4000000000), To<long, Long>(1L << 40), To<ulong, ULong>(ulong.MaxValue), To<int, Color>(12345),
            };
            public static object ToOtherNumbers() => new object[]
            {
                To<Color, long>(Color.Dark), To<Color, byte>(Color.Blue), To<Color, double>(Color.Dark), To<Color, float>(Color.Blue),
                To<Long, int>(Long.X), To<ULong, double>(ULong.X), To<Tiny, char>(Tiny.Top), To<Signed, uint>(Signed.Low),
            };
            public static object FromOtherNumbers() => new object[]
            {
                To<long, Color>(1L << 33), To<int, Tiny>(258), To<double, Color>(2.9), To<char, Color>('a'), To<uint, Signed>(200u),
            };
            public static object EnumToEnum() => new object[]
            {
                To<Color, Tiny>(Color.Blue), To<Tiny, Color>(Tiny.Top), To<Color, UInt>(Color.Dark), To<Color, Color>(Color.Blue),
            };
            public static object CheckedFits() => new object[] { Checked<int, Tiny>(255), Checked<Color, long>(Color.Dark), Checked<Color, short>(Color.Blue) };
            public static object CheckedToByte() => Checked<Color, byte>(Color.Blue);
            public static object CheckedToUInt() => Checked<Color, uint>(Color.Dark);
            public static object CheckedFromInt() => Checked<int, Tiny>(256);
            public static object CheckedEnumToEnum() => Checked<Color, Tiny>(Color.Dark);
            public static object CheckedNaN() => Checked<double, Color>(double.NaN);
            public static object NullableToUnderlying() => new object[]
            {
                To<Color?, int?>(Color.Blue), To<Color?, int?>(null), To<int?, Color?>(300), To<int?, Color?>(null),
                To<Color?, int>(Color.Blue), To<Color, int?>(Color.Blue), To<int, Color?>(1), To<int?, Color>(1),
                To<Color?, Tiny?>(Color.Green), To<Color?, Tiny?>(null), To<Color, Color?>(Color.Green), To<Color?, Color>(Color.Green),
            };
            public static object NullableNullToInt() => To<Color?, int>(null);
            public static object NullableNullToEnum() => To<Color?, Color>(null);
            public static object NullableNullToOtherEnum() => To<Color?, Tiny>(null);
            public static object NullIntToEnum() => To<int?, Color>(null);
            public static object UnboxEnum() => new object[]
            {
                To<object, Color>(Color.Blue), To<object, Color?>(Color.Blue), To<object, Color?>(null), To<Enum, Color>(Color.Red),
            };
            public static object UnboxIntAsEnum() => To<object, Color>(300);
            public static object UnboxEnumAsInt() => To<object, int>(Color.Blue);
            public static object UnboxOtherEnum() => To<object, Color>(Tiny.A);
            public static object UnboxLongAsEnum() => To<object, Color>(300L);
            public static object UnboxNullAsEnum() => To<object, Color>(null);
            public static object BoxEnum() => new object[] { To<Color, object>(Color.Blue), To<Color, Enum>(Color.Dark), To<Color, IConvertible>(Color.Red) };
            public static object SwitchOnEnum()
            {
                var value = Expression.Parameter(typeof(Color));
                var run = Expression.Lambda<Func<Color, int>>(Expression.Switch(value, Tree.Const(9),
                    Expression.SwitchCase(Tree.Const(1), Tree.Const(Color.Red), Tree.Const(Color.Dark)),
                    Expression.SwitchCase(Tree.Const(2), Tree.Const(Color.Blue))), value).Compile();
                return new object[] { run(Color.Red), run(Color.Dark), run(Color.Blue), run(Color.Green) };
            }
            public static object EnumToDecimal() => Tree.Run<decimal>(Expression.Convert(Tree.Const(Color.Dark), typeof(decimal)));
        """;
}
