// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// The members a type inherits from object, ValueType and Enum, called from a tree on every kind of receiver. The compiler
// has code of its own for many of them, which a call from a tree must reach too.
public sealed class ExpressionInheritedMembersCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void InheritedMembersRunAsOnDesktop() =>
        runner.Run(ExpressionShapesFixture.Create("InheritedMembers", Cases));

    private const string Cases = """
            public enum Color { Red, Green, Blue }
            public enum Wide : long { None, Far = 1L << 40 }
            public struct Plain { public int A; public string B; }
            public struct Own
            {
                public int A;
                public override int GetHashCode() => A;
                public override bool Equals(object other) => other is Own own && own.A == A;
                public override string ToString() => "own" + A;
            }
            public sealed class Node { }
            private static readonly object Green = Color.Green;
            private static readonly object Three = new Plain { A = 3, B = "x" };
            private static readonly object Four = new Plain { A = 4, B = "x" };
            private static R Ask<T, R>(Expression<Func<T, R>> tree, T value) => tree.Compile()(value);

            public static object EnumEquals() =>
                new object[] { Ask((Color c) => c.Equals(Green), Color.Green), Ask((Color c) => c.Equals(Green), Color.Red) };
            public static object EnumHashCode() =>
                new object[] { Ask((Color c) => c.GetHashCode(), Color.Blue), Ask((Wide w) => w.GetHashCode() == Wide.Far.GetHashCode(), Wide.Far) };
            public static object EnumToString() => new object[] { Ask((Color c) => c.ToString(), Color.Blue), Ask((Color c) => c.ToString(), (Color)7) };
            public static object BoxedEnum() => new object[]
            {
                Ask((object o) => o.Equals(Green), Color.Green), Ask((object o) => o.GetHashCode(), Color.Blue), Ask((object o) => o.ToString(), Color.Red),
            };
            public static object EnumThroughAnInterface() => new object[]
            {
                Ask((IComparable c) => c.CompareTo(Green) < 0, Color.Red), Ask((IConvertible c) => c.ToInt32(null), Color.Blue),
            };
            public static object NullableEnum() => new object[]
            {
                Ask((Color? c) => c.Equals(Green), Color.Green), Ask((Color? c) => c.GetHashCode(), Color.Blue), Ask((Color? c) => c.ToString(), Color.Red),
            };
            public static object StructEquals() =>
                new object[] { Ask((Plain p) => p.Equals(Three), (Plain)Three), Ask((Plain p) => p.Equals(Four), (Plain)Three) };
            public static object StructHashCode() => Ask((Plain p) => p.GetHashCode(), (Plain)Three) == Three.GetHashCode();
            public static object NullableStruct() =>
                new object[] { Ask((Plain? p) => p.Equals(Three), (Plain?)(Plain)Three), Ask((Plain? p) => p.Equals(Three), (Plain?)null) };
            public static object OwnStruct() => new object[]
            {
                Ask((Own o) => o.Equals(new Own { A = 5 }), new Own { A = 5 }), Ask((Own o) => o.GetHashCode(), new Own { A = 5 }),
                Ask((object o) => o.ToString(), new Own { A = 5 }),
            };
            public static object ClassEquals() => new object[] { Ask((Node n) => n.Equals(n), new Node()), Ask((Node n) => n.Equals(Green), new Node()) };
            public static object OtherReferences() => new object[]
            {
                Ask((string s) => s.GetHashCode() == "ab".GetHashCode(), "ab"), Ask((int[] a) => a.Equals(a), new int[2]),
                Ask((Action a) => a.Equals(a), () => { }), Ask((Action a) => a.GetHashCode() == a.GetHashCode(), () => { }),
            };
        """;
}
