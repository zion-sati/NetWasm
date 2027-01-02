// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// Constructors the compiler replaces with a call, native integers' constructors, the methods delegates inherit, and
// comparisons with null of a struct that declares no equality.
public sealed class ExpressionCreationCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ConstructorsDelegatesAndComparisonsWithNullRunAsOnDesktop() =>
        runner.Run(ExpressionShapesFixture.Create("Creation", Cases));

    private const string Cases = """
            public struct Spot
            {
                public int X;
                public Spot(int x) { X = x; }
            }
            public struct Named
            {
                public string Name;
                public Named(string name) { Name = name; }
            }
            public sealed class Box
            {
                public int Count = 7;
                public long Long = -6;
                public uint UInt = 8;
                public ulong ULong = 9;
                public nint Size = -5;
                public int? NoCount;
                public char[] Letters = { 'x', 'y', 'z' };
                public char[] NoLetters;
                public Spot? Spot = new Spot(2);
                public Spot? NoSpot;
                public Named? Name = new Named("n");
                public Named? NoName;
                public Func<int, int> Twice = n => n * 2;
                public Func<int, int> Next = n => n + 1;
            }
            public static int Last(Func<int, int> chain, int value) => chain is null ? -1 : chain(value) * 10 + chain.GetInvocationList().Length;
            private static R Ask<R>(Expression<Func<Box, R>> tree) => tree.Compile()(new Box());

            public static object Strings() => new object[]
            {
                Ask(b => new string('a', b.Count)), Ask(b => new string(b.Letters)), Ask(b => new string(b.Letters, 1, 2)), Ask(b => new string(b.NoLetters)),
                Ask(b => new string('a', 0)), Ask(b => new string('b', 2).Length + new string('c', 3)),
            };
            public static object StringOfANegativeLength() => Ask(b => new string('a', -b.Count));
            public static object StringOutsideItsLetters() => Ask(b => new string(b.Letters, 2, 2));
            public static object Nullables() => new object[]
            {
                Ask(b => new int?(b.Count)), Ask(b => new int?(b.Count).HasValue), Ask(b => new Spot?(new Spot(b.Count)).Value.X), Ask(b => new nint?(b.Size)),
            };
            public static object NewNativeIntegers() => new object[]
            {
                Ask(b => new nint(b.Count)), Ask(b => new nint(b.Long)), Ask(b => new nuint(b.UInt)), Ask(b => new nuint(b.ULong)),
            };
            public static object Delegates() => new object[]
            {
                Ask(b => Last(b.Twice + b.Next, b.Count)), Ask(b => Last(b.Twice - b.Next, b.Count)), Ask(b => Last(b.Twice - b.Twice, b.Count)),
                Ask(b => b.Twice == null), Ask(b => b.Twice == b.Twice), Ask(b => b.Twice.Equals(b.Next)), Ask(b => b.Twice.GetInvocationList().Length),
            };
            public static object ComparisonsWithNull() => new object[]
            {
                Ask(b => b.Spot == null), Ask(b => b.Spot != null), Ask(b => b.NoSpot == null), Ask(b => null != b.NoSpot),
                Ask(b => b.Name == null), Ask(b => b.NoName == null), Ask(b => b.NoName != null), Ask(b => b.NoCount == null),
            };
        """;
}
