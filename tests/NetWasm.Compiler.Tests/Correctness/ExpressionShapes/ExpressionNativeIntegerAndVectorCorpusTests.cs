// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// Members and delegates whose values are native integers, which are as wide as an address, or vectors, which travel in a
// Wasm vector and not in memory.
public sealed class ExpressionNativeIntegerAndVectorCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void NativeIntegersAndVectorsRunAsOnDesktop() =>
        runner.Run(ExpressionShapesFixture.Create("NativeIntegersAndVectors", Cases));

    private const string Cases = """
            public sealed class Machine
            {
                public nint Size;
                public Vector128<int> Lanes;
                public nint? MaybeSize;
                public Vector128<int>? MaybeLanes;
                public static nuint Shared = 40;
                public static Vector128<int> SharedLanes = Vector128.Create(5, 6, 7, 8);
                public Machine(nint size, Vector128<int> lanes) { Size = size; Lanes = lanes; }
                public nint Double => Size * 2;
                public nuint Grow(byte by, nuint size, long and) => size + by + (nuint)and;
                public Vector128<int> Plus(int first, Vector128<int> other, int last) => Lanes + other + Vector128.Create(first, 0, 0, last);
                public nint? Maybe(bool has) => has ? Size : null;
                public Vector128<int>? MaybePlus(bool has) => has ? Lanes : null;
                public nint Or(nint? size, Vector128<int>? lanes) => (size ?? 1) + (lanes ?? Lanes).GetElement(0);
            }
            public delegate Vector128<int> Joins(Vector128<int> one, nint by);
            private static readonly Vector128<int> Few = Vector128.Create(1, -2, 3, 4);
            private static Machine New() => new(-3, Few);
            private static string Text(Vector128<int> lanes) => lanes.GetElement(0) + " " + lanes.GetElement(1) + " " + lanes.GetElement(2) + " " + lanes.GetElement(3);
            private static string Text(Vector128<int>? lanes) => lanes is { } some ? Text(some) : "none";
            private static R Ask<R>(Expression<Func<Machine, R>> tree) => tree.Compile()(New());
            private static Expression Read(Machine machine, MemberInfo member) => Expression.MakeMemberAccess(machine is null ? null : Tree.Const(machine), member);

            public static object NativeIntegers() => new object[]
            {
                Ask(m => m.Size), Ask(m => m.Double), Ask(m => Machine.Shared), Ask(m => m.Grow(200, 7, 1)), Ask(m => new Machine(9, Few).Size),
            };
            public static object NullableNativeIntegers() => new object[]
            {
                Ask(m => m.MaybeSize), Ask(m => m.Maybe(true)), Ask(m => m.Maybe(false)), Ask(m => m.Or(m.Size, null)), Ask(m => m.Or(null, Few)),
            };
            public static object Vectors() => new object[]
            {
                Text(Ask(m => m.Lanes)), Text(Ask(m => Machine.SharedLanes)), Text(Ask(m => m.Plus(10, Few, 20))), Text(Ask(m => new Machine(9, Few).Lanes)),
            };
            public static object NullableVectors() => new object[]
            {
                Text(Ask(m => m.MaybeLanes)), Text(Ask(m => m.MaybePlus(true))), Text(Ask(m => m.MaybePlus(false))),
            };
            public static object Assigned()
            {
                var machine = New();
                Tree.Do(Expression.Assign(Read(machine, Tree.Member((Machine m) => m.Size)), Tree.Const<nint>(11)));
                Tree.Do(Expression.Assign(Read(machine, Tree.Member((Machine m) => m.Lanes)), Tree.Const(Machine.SharedLanes)));
                Tree.Do(Expression.Assign(Read(machine, Tree.Member((Machine m) => m.MaybeSize)), Tree.Const<nint?>(12)));
                Tree.Do(Expression.Assign(Read(machine, Tree.Member((Machine m) => m.MaybeLanes)), Tree.Const<Vector128<int>?>(Few)));
                Tree.Do(Expression.Assign(Read(null, Tree.Member((Machine m) => Machine.Shared)), Tree.Const<nuint>(13)));
                return new object[] { machine.Size, Text(machine.Lanes), machine.MaybeSize, Text(machine.MaybeLanes), Machine.Shared };
            }
            public static object Delegates()
            {
                Joins join = (one, by) => one * (int)by;
                Expression<Joins> tree = (one, by) => new Machine(by, one).Plus(1, one, 2);
                var invoked = Expression.Lambda<Func<Vector128<int>>>(Expression.Invoke(tree, Tree.Const(Few), Tree.Const<nint>(3)));
                return new object[] { Text(tree.Compile()(Few, 3)), Text(invoked.Compile()()), Text((Vector128<int>)join.DynamicInvoke(Few, (nint)2)) };
            }
        """;
}
