// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// The compiler puts code of its own at each call of these methods, so they have no function of their own. A tree calls
// each one through a function, as a delegate to it does. ReplacedMethodsInTreesTests names the methods this must cover.
public sealed class ExpressionReplacedMethodsCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ReplacedMethodsRunAsOnDesktop() =>
        runner.Run(ExpressionShapesFixture.Create("ReplacedMethods", Cases));

    internal const string Cases = """
            [Flags] public enum Access { None, Read, Write, Both }
            public struct Holds { public string A; public int B; }
            public sealed class Node { public int A; }
            private static R Ask<T, R>(Expression<Func<T, R>> tree, T value) => tree.Compile()(value);
            private static R Ask<T, U, R>(Expression<Func<T, U, R>> tree, T first, U second) => tree.Compile()(first, second);

            public static object StringMembers() => new object[]
            {
                Ask((string s) => s.Length, "four"), Ask((string s) => s[1], "four"), Ask((string s) => s.Length > 2 && s[0] == 'f', "four"),
            };
            public static object StringOfNull() => Ask((string s) => s.Length, (string)null);
            public static object CharacterOutOfRange() => Ask((string s, int i) => s[i], "four", 4);
            public static object ArrayMembers() => new object[]
            {
                Ask((int[,] a) => a.Rank, new int[2, 3]), Ask((int[,] a, int d) => a.GetLength(d), new int[2, 3], 1),
                Ask((Array a) => a.GetLowerBound(0), new string[2]),
            };
            public static object ArrayDimensionOutOfRange() => Ask((int[] a) => a.GetLength(1), new int[2]);
            public static object EnumMembers() => new object[]
            {
                Ask((Access a) => a.HasFlag(Access.Write), Access.Both), Ask((Access a, Access b) => a.HasFlag(b), Access.Read, Access.Write),
                Ask((Access a) => a.CompareTo(Access.Read), Access.Both), Ask((Access a) => a.GetTypeCode(), Access.Read),
                Ask((Access a) => a.ToString("d"), Access.Both), Ask((Access a, string f) => a.ToString(f), Access.Both, "x"),
                Ask((Enum e) => e.HasFlag(Access.Read), Access.Read), Ask((Enum e) => e.ToString((IFormatProvider)null), Access.Read),
                Ask((Enum e) => e.ToString("d", null), Access.Both),
            };
            public static object FlagOfAnotherEnum() => Ask((Access a) => a.HasFlag(DayOfWeek.Monday), Access.Both);
            public static object Doubles() => new object[]
            {
                Ask((double x) => Math.Sqrt(x), 2.25), Ask((double x) => Math.Abs(x), -0.0), Ask((double x) => Math.Ceiling(x), 1.2),
                Ask((double x) => Math.Floor(x), -1.2), Ask((double x) => Math.Truncate(x), -1.7), Ask((double x) => Math.Round(x), 2.5),
                Ask((double x, double y) => Math.CopySign(x, y), 3.0, -1.0), Ask((double x, double y) => Math.Max(x, y), 3.0, double.NaN),
                Ask((double x, double y) => Math.Min(x, y), 0.0, -0.0),
            };
            public static object Singles() => new object[]
            {
                Ask((float x) => MathF.Sqrt(x), 2.25f), Ask((float x) => MathF.Abs(x), -3f), Ask((float x) => MathF.Ceiling(x), 1.2f),
                Ask((float x) => MathF.Floor(x), -1.2f), Ask((float x) => MathF.Truncate(x), -1.7f), Ask((float x) => MathF.Round(x), 3.5f),
                Ask((float x, float y) => MathF.CopySign(x, y), 3f, -1f), Ask((float x, float y) => MathF.Max(x, y), 3f, 4f),
                Ask((float x, float y) => MathF.Min(x, y), 3f, float.NaN), Ask((float x) => Math.Abs(x), -3f),
                Ask((float x, float y) => Math.Max(x, y), 3f, 4f), Ask((float x, float y) => Math.Min(x, y), 3f, 4f),
            };
            public static object Quotients() => new object[]
            {
                Ask((int x, int y) => Math.DivRem(x, y).ToString(), 17, 5), Ask((long x, long y) => Math.DivRem(x, y).Item2, -17L, 5L),
                Ask((byte x, byte y) => byte.DivRem(x, y).Item1, (byte)17, (byte)5), Ask((int x, int y) => int.DivRem(x, y).Item2, 17, 5),
                Ask((ulong x, ulong y) => ulong.DivRem(x, y).Item1, 17UL, 5UL), Ask((sbyte x, sbyte y) => sbyte.DivRem(x, y).Item2, (sbyte)-17, (sbyte)5),
                Ask((short x, short y) => short.DivRem(x, y).Item1, (short)-17, (short)5), Ask((ushort x, ushort y) => ushort.DivRem(x, y).Item2, (ushort)17, (ushort)5),
                Ask((uint x, uint y) => uint.DivRem(x, y).Item1, 17u, 5u), Ask((long x, long y) => long.DivRem(x, y).Item1, -17L, 5L),
                Ask((nint x, nint y) => nint.DivRem(x, y).Item1, (nint)(-17), (nint)5).ToString(), Ask((nuint x, nuint y) => nuint.DivRem(x, y).Item2, (nuint)17, (nuint)5).ToString(),
                Ask((sbyte x, sbyte y) => Math.DivRem(x, y).Item1, (sbyte)-17, (sbyte)5), Ask((short x, short y) => Math.DivRem(x, y).Item2, (short)-17, (short)5),
                Ask((byte x, byte y) => Math.DivRem(x, y).Item2, (byte)17, (byte)5), Ask((ushort x, ushort y) => Math.DivRem(x, y).Item1, (ushort)17, (ushort)5),
                Ask((uint x, uint y) => Math.DivRem(x, y).Item2, 17u, 5u), Ask((ulong x, ulong y) => Math.DivRem(x, y).Item2, 17UL, 5UL),
                Ask((nint x, nint y) => Math.DivRem(x, y).Item2, (nint)(-17), (nint)5).ToString(), Ask((nuint x, nuint y) => Math.DivRem(x, y).Item1, (nuint)17, (nuint)5).ToString(),
            };
            public static object QuotientOfZero() => Ask((int x, int y) => int.DivRem(x, y).Item1, 17, 0);
            public static object Bits() => new object[]
            {
                Ask((float x) => BitConverter.SingleToInt32Bits(x), 1.5f), Ask((int x) => BitConverter.Int32BitsToSingle(x), 0x3FC00000),
                Ask((double x) => BitConverter.DoubleToInt64Bits(x), 1.5), Ask((long x) => BitConverter.Int64BitsToDouble(x), 0x3FF8000000000000L),
                Ask((uint x) => System.Numerics.BitOperations.LeadingZeroCount(x), 9u), Ask((ulong x) => System.Numerics.BitOperations.LeadingZeroCount(x), 9UL),
                Ask((uint x) => System.Numerics.BitOperations.Log2(x), 9u), Ask((ulong x) => System.Numerics.BitOperations.Log2(x), 9UL),
                Ask((uint x) => System.Numerics.BitOperations.PopCount(x), 9u), Ask((ulong x) => System.Numerics.BitOperations.PopCount(x), 9UL),
                Ask((int x) => System.Numerics.BitOperations.TrailingZeroCount(x), 8), Ask((ulong x) => System.Numerics.BitOperations.TrailingZeroCount(x), 8UL),
                Ask((uint x, int y) => System.Numerics.BitOperations.RotateLeft(x, y), 9u, 31), Ask((ulong x, int y) => System.Numerics.BitOperations.RotateLeft(x, y), 9UL, 63),
                Ask((uint x, int y) => System.Numerics.BitOperations.RotateRight(x, y), 9u, 1), Ask((ulong x, int y) => System.Numerics.BitOperations.RotateRight(x, y), 9UL, 1),
                Ask((uint x) => System.Numerics.BitOperations.TrailingZeroCount(x), 8u), Ask((long x) => System.Numerics.BitOperations.TrailingZeroCount(x), 8L),
                Ask((nint x) => System.Numerics.BitOperations.TrailingZeroCount(x), (nint)8), Ask((nuint x) => System.Numerics.BitOperations.TrailingZeroCount(x), (nuint)8),
                IntPtr.Size * 8 - Ask((nuint x) => System.Numerics.BitOperations.LeadingZeroCount(x), (nuint)9), Ask((nuint x) => System.Numerics.BitOperations.Log2(x), (nuint)9),
                Ask((nuint x) => System.Numerics.BitOperations.PopCount(x), (nuint)9), Ask((nuint x, int y) => System.Numerics.BitOperations.RotateLeft(x, y), (nuint)9, 1).ToString(),
                Ask((nuint x, int y) => System.Numerics.BitOperations.RotateRight(x, y), (nuint)16, 1).ToString(),
            };
            public static object Types() => new object[]
            {
                Ask((Type t) => Nullable.GetUnderlyingType(t), typeof(int?)) == typeof(int), Ask((Type t) => Nullable.GetUnderlyingType(t) == null, typeof(int)),
                Ask((int x) => RuntimeHelpers.IsReferenceOrContainsReferences<Holds>(), 0), Ask((int x) => RuntimeHelpers.IsReferenceOrContainsReferences<long>(), 0),
                Ask((int x) => Unsafe.SizeOf<long>(), 0), Ask((object o) => Unsafe.As<Node>(o).A, new Node { A = 6 }),
                Ask((int x) => IntPtr.Size == UIntPtr.Size, 0),
            };
            private static readonly Vector128<int> First = Vector128.Create(1, -2, 3, 4), Second = Vector128.Create(1, 5, -3, 4);
            private static readonly Vector128<float> Floats = Vector128.Create(1f, 2f, 3f, 4f);
            private static string Lanes<T>(Vector128<T> value)
            {
                var lanes = "";
                for (var lane = 0; lane < Vector128<T>.Count; lane++) lanes += value.GetElement(lane) + " ";
                return lanes;
            }
            private static Vector128<T> Filled<T>(T value) => Ask((T x) => Vector128.Create(x), value);
            public static object VectorsOfOneNumber() => new object[]
            {
                Ask((float x) => Vector128.Create(x), 1.5f).GetElement(0).ToString(),
                Ask((float x) => Vector128.CreateScalar(x), 1.5f).GetElement(0).ToString(),
                Ask((float x) => Vector128.CreateScalarUnsafe(x), 1.5f).GetElement(0).ToString(),
                Ask((double x) => Vector128.Create(x), 2.5).GetElement(0).ToString(),
                Ask((double x) => Vector128.CreateScalar(x), 2.5).GetElement(0).ToString(),
                Ask((double x) => Vector128.CreateScalarUnsafe(x), 2.5).GetElement(0).ToString(),
                Ask((sbyte x) => Vector128.Create(x), (sbyte)-3).GetElement(0).ToString(),
                Ask((sbyte x) => Vector128.CreateScalar(x), (sbyte)-3).GetElement(0).ToString(),
                Ask((sbyte x) => Vector128.CreateScalarUnsafe(x), (sbyte)-3).GetElement(0).ToString(),
                Ask((short x) => Vector128.Create(x), (short)-4).GetElement(0).ToString(),
                Ask((short x) => Vector128.CreateScalar(x), (short)-4).GetElement(0).ToString(),
                Ask((short x) => Vector128.CreateScalarUnsafe(x), (short)-4).GetElement(0).ToString(),
                Ask((int x) => Vector128.Create(x), -5).GetElement(0).ToString(),
                Ask((int x) => Vector128.CreateScalar(x), -5).GetElement(0).ToString(),
                Ask((int x) => Vector128.CreateScalarUnsafe(x), -5).GetElement(0).ToString(),
                Ask((long x) => Vector128.Create(x), -6L).GetElement(0).ToString(),
                Ask((long x) => Vector128.CreateScalar(x), -6L).GetElement(0).ToString(),
                Ask((long x) => Vector128.CreateScalarUnsafe(x), -6L).GetElement(0).ToString(),
                Ask((nint x) => Vector128.Create(x), (nint)(-7)).GetElement(0).ToString(),
                Ask((nint x) => Vector128.CreateScalar(x), (nint)(-7)).GetElement(0).ToString(),
                Ask((nint x) => Vector128.CreateScalarUnsafe(x), (nint)(-7)).GetElement(0).ToString(),
                Ask((nuint x) => Vector128.Create(x), (nuint)8).GetElement(0).ToString(),
                Ask((nuint x) => Vector128.CreateScalar(x), (nuint)8).GetElement(0).ToString(),
                Ask((nuint x) => Vector128.CreateScalarUnsafe(x), (nuint)8).GetElement(0).ToString(),
                Ask((byte x) => Vector128.Create(x), (byte)9).GetElement(0).ToString(),
                Ask((byte x) => Vector128.CreateScalar(x), (byte)9).GetElement(0).ToString(),
                Ask((byte x) => Vector128.CreateScalarUnsafe(x), (byte)9).GetElement(0).ToString(),
                Ask((ushort x) => Vector128.Create(x), (ushort)10).GetElement(0).ToString(),
                Ask((ushort x) => Vector128.CreateScalar(x), (ushort)10).GetElement(0).ToString(),
                Ask((ushort x) => Vector128.CreateScalarUnsafe(x), (ushort)10).GetElement(0).ToString(),
                Ask((uint x) => Vector128.Create(x), 11u).GetElement(0).ToString(),
                Ask((uint x) => Vector128.CreateScalar(x), 11u).GetElement(0).ToString(),
                Ask((uint x) => Vector128.CreateScalarUnsafe(x), 11u).GetElement(0).ToString(),
                Ask((ulong x) => Vector128.Create(x), 12UL).GetElement(0).ToString(),
                Ask((ulong x) => Vector128.CreateScalar(x), 12UL).GetElement(0).ToString(),
                Ask((ulong x) => Vector128.CreateScalarUnsafe(x), 12UL).GetElement(0).ToString(),
                Lanes(Filled(3)), Lanes(Filled(4.5)),
            };
            public static object VectorsOfNumbers() => new object[]
            {
                Lanes(Ask((float x) => Vector128.Create(x, 1, 2, 3), (float)20)),
                Lanes(Ask((double x) => Vector128.Create(x, 1), (double)20)),
                Lanes(Ask((sbyte x) => Vector128.Create(x, (sbyte)1, (sbyte)2, (sbyte)3, (sbyte)4, (sbyte)5, (sbyte)6, (sbyte)7, (sbyte)8, (sbyte)9, (sbyte)10, (sbyte)11, (sbyte)12, (sbyte)13, (sbyte)14, (sbyte)15), (sbyte)20)),
                Lanes(Ask((short x) => Vector128.Create(x, (short)1, (short)2, (short)3, (short)4, (short)5, (short)6, (short)7), (short)20)),
                Lanes(Ask((int x) => Vector128.Create(x, 1, 2, 3), (int)20)),
                Lanes(Ask((long x) => Vector128.Create(x, 1), (long)20)),
                Lanes(Ask((byte x) => Vector128.Create(x, (byte)1, (byte)2, (byte)3, (byte)4, (byte)5, (byte)6, (byte)7, (byte)8, (byte)9, (byte)10, (byte)11, (byte)12, (byte)13, (byte)14, (byte)15), (byte)20)),
                Lanes(Ask((ushort x) => Vector128.Create(x, (ushort)1, (ushort)2, (ushort)3, (ushort)4, (ushort)5, (ushort)6, (ushort)7), (ushort)20)),
                Lanes(Ask((uint x) => Vector128.Create(x, 1, 2, 3), (uint)20)),
                Lanes(Ask((ulong x) => Vector128.Create(x, 1), (ulong)20)),
            };
            public static object VectorArithmetic() => new object[]
            {
                Lanes(Ask((int a) => Vector128<int>.AllBitsSet, 1)),
                Lanes(Ask((Vector128<int> a) => Vector128.Abs(a), First)),
                Lanes(Ask((Vector128<int> a, Vector128<int> b) => Vector128.Max(a, b), First, Second)),
                Lanes(Ask((Vector128<int> a, Vector128<int> b) => Vector128.ConditionalSelect(a, b, a), First, Second)),
                Lanes(Ask((Vector128<int> a, int b) => Vector128.Multiply(a, b), First, 3)),
                Lanes(Ask((Vector128<int> a, int b) => Vector128.Multiply(b, a), First, 3)),
                Ask((Vector128<int> a, Vector128<int> b) => Vector128.EqualsAny(a, b), First, Second),
                Ask((Vector128<int> a) => Vector128.ExtractMostSignificantBits(a), First),
                Ask((Vector128<int> a) => Vector128.Sum(a), First),
                Ask((Vector128<int> a, int b) => Vector128.GetElement(a, b), First, 1),
                Lanes(Ask((Vector128<int> a, int b) => Vector128.WithElement(a, 2, b), First, 9)),
            };
            public static object VectorHalves() => new object[]
            {
                Lanes(Vector128.Create(Ask((Vector128<int> a) => Vector128.GetLower(a), First), Vector64.Create(7, 8))),
                Lanes(Ask((Vector128<int> a, Vector64<int> b) => Vector128.WithUpper(a, b), First, Vector64.Create(7, 8))),
                Lanes(Ask((Vector64<int> a, Vector64<int> b) => Vector128.Create(a, b), Vector64.Create(5, 6), Vector64.Create(7, 8))),
                Lanes(Ask((Vector64<int> a) => Vector64.ToVector128(a), Vector64.Create(5, 6))),
            };
            public static object VectorOperators() => new object[]
            {
                Ask((Vector128<int> a) => a[1], First),
                Lanes(Ask((Vector128<int> a, Vector128<int> b) => a + b, First, Second)),
                Lanes(Ask((Vector128<int> a, int b) => a * b, First, 3)),
                Lanes(Ask((Vector128<int> a, int b) => b * a, First, 3)),
                Ask((Vector128<int> a, Vector128<int> b) => a == b, First, First),
                Lanes(Ask((Vector128<int> a, int b) => a << b, First, 3)),
                Lanes(Ask((Vector128<int> a) => -a, First)),
            };
            public static object VectorsAsNumerics() => new object[]
            {
                Ask((Vector128<float> a) => a.AsVector2(), Floats).Y,
                Lanes(Ask((System.Numerics.Vector2 a) => a.AsVector128(), new System.Numerics.Vector2(1, 2))),
                Ask((Vector128<float> a) => a.AsVector3(), Floats).Z,
                Lanes(Ask((System.Numerics.Vector3 a) => a.AsVector128(), new System.Numerics.Vector3(1, 2, 3))),
                Ask((Vector128<float> a) => a.AsVector4(), Floats).W,
                Lanes(Ask((System.Numerics.Vector4 a) => a.AsVector128(), new System.Numerics.Vector4(1, 2, 3, 4))),
                Ask((Vector128<float> a) => a.AsPlane(), Floats).D,
                Lanes(Ask((System.Numerics.Plane a) => a.AsVector128(), new System.Numerics.Plane(1, 2, 3, 4))),
                Ask((Vector128<float> a) => a.AsQuaternion(), Floats).W,
                Lanes(Ask((System.Numerics.Quaternion a) => a.AsVector128(), new System.Numerics.Quaternion(1, 2, 3, 4))),
                Lanes(Ask((System.Numerics.Vector<int> a) => a.AsVector128(), Ask((Vector128<int> a) => a.AsVector(), First))),
            };
            public static object Collector()
            {
                Expression<Action<object>> suppress = o => GC.SuppressFinalize(o), register = o => GC.ReRegisterForFinalize(o);
                suppress.Compile()(new Node());
                register.Compile()(new Node());
                return "ran";
            }
        """;
}
