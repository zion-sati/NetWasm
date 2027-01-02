// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// The casts and operators of nint and nuint, whose methods C# leaves unnamed in a tree and the factories find.
public sealed class ExpressionNativeIntegerOperatorCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void TheOperatorsRunAsOnDesktop() => runner.Run(ExpressionShapesFixture.Create("NativeIntegerOperators", Cases));

    private const string Cases = """
            public sealed class Box
            {
                public int Count = 7;
                public long Long = -6;
                public uint UInt = 8;
                public ulong ULong = 9;
                public nint Size = -5;
                public nuint USize = 4;
                public int? NoCount;
                public nint? NoSize;
                public nint? SomeSize = 3;
                public nuint? NoUSize;
                public long Far = 1L << 32;
                public ulong UFar = 1UL << 32;
                public nint Wide = unchecked((nint)(1L << 32));
                public nuint UWide = unchecked((nuint)(1UL << 32));
            }
            private static R Ask<R>(Expression<Func<Box, R>> tree) => tree.Compile()(new Box());
            private static Expression Size(int value) => Tree.Const<nint>(value);

            public static object Casts() => new object[]
            {
                Ask(b => (nint)b.Count), Ask(b => (nint)b.Long), Ask(b => (int)b.Size), Ask(b => (long)b.Size),
                Ask(b => (nuint)b.UInt), Ask(b => (nuint)b.ULong), Ask(b => (uint)b.USize), Ask(b => (ulong)b.USize),
                Ask(b => checked((nint)b.Long)), Ask(b => checked((int)b.Size)),
            };
            private static bool Overflows<R>(Expression<Func<Box, R>> tree)
            {
                var run = tree.Compile();
                try
                {
                    run(new Box());
                    return false;
                }
                catch (OverflowException)
                {
                    return true;
                }
            }
            // A native integer of 32 bits holds no such number, and one of 64 bits holds one that no int does.
            public static object CastsThatDoNotFit() => new object[]
            {
                Overflows(b => (nint)b.Far) == (IntPtr.Size == 4), Overflows(b => (nuint)b.UFar) == (IntPtr.Size == 4),
                Overflows(b => (int)b.Wide) == (IntPtr.Size == 8), Overflows(b => (uint)b.UWide) == (IntPtr.Size == 8),
            };
            public static object LiftedCasts() => new object[]
            {
                Ask(b => (nint?)b.Count), Ask(b => (nint?)b.NoCount), Ask(b => (int?)b.NoSize), Ask(b => (long?)b.SomeSize), Ask(b => (ulong?)b.NoUSize),
            };
            public static object CastOfNoValue() => Ask(b => (nint)b.NoCount);
            public static object Equalities() => new object[]
            {
                Ask(b => b.Size == b.Size), Ask(b => b.Size != b.Size), Ask(b => b.USize == b.USize), Ask(b => b.USize != b.USize), Ask(b => b.Size == b.Count),
                Ask(b => b.SomeSize == b.Size), Ask(b => b.NoSize == b.NoSize), Ask(b => b.NoSize != b.SomeSize), Ask(b => b.NoSize == null), Ask(b => b.SomeSize != null),
            };
            public static object BuiltByHand() => new object[]
            {
                Tree.Run<nint>(Expression.Add(Size(5), Expression.Constant(2))), Tree.Run<nint>(Expression.Subtract(Size(5), Expression.Constant(7))),
                Tree.Run<nuint>(Expression.Add(Tree.Const<nuint>(5), Expression.Constant(2))), Tree.Run<nuint>(Expression.Subtract(Tree.Const<nuint>(5), Expression.Constant(2))),
                Tree.Run<bool>(Expression.Equal(Size(5), Size(5))), Tree.Run<bool>(Expression.NotEqual(Size(5), Size(5))),
                Tree.Run<int>(Expression.Convert(Size(5), typeof(int))), Tree.Run<nint>(Expression.ConvertChecked(Tree.Const(5L), typeof(nint))),
            };
            private static object[] Facts(MethodInfo method, Type owner, Type result, params Type[] parameters)
            {
                var facts = new List<object>
                {
                    method.Name, method.DeclaringType == owner, method.ReturnType == result, method.IsStatic, method.GetParameters().Length == parameters.Length,
                };
                for (var index = 0; index < parameters.Length; index++) facts.Add(method.GetParameters()[index].ParameterType == parameters[index]);
                return facts.ToArray();
            }
            public static object MethodsOfNodes() => new object[]
            {
                Facts(Expression.Convert(Size(5), typeof(int)).Method, typeof(nint), typeof(int), typeof(nint)),
                Facts(Expression.Convert(Tree.Const(5UL), typeof(nuint)).Method, typeof(nuint), typeof(nuint), typeof(ulong)),
                Facts(Expression.Equal(Size(5), Size(5)).Method, typeof(nint), typeof(bool), typeof(nint), typeof(nint)),
                Facts(Expression.Add(Size(5), Expression.Constant(2)).Method, typeof(nint), typeof(nint), typeof(nint), typeof(int)),
            };
            public static object NoConversionFromAByte() => Expression.Convert(Tree.Const((byte)1), typeof(nint)).ToString();
            public static object NoConversionBetweenNativeIntegers() => Expression.Convert(Size(1), typeof(nuint)).ToString();
            public static object NoAdditionOfTwoNativeIntegers() => Expression.Add(Size(1), Size(2)).ToString();
            public static object NoNegationOfANativeInteger() => Expression.Negate(Size(1)).ToString();
        """;
}
