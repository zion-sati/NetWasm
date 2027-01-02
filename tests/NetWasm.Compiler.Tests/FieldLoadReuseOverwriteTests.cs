// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Memory may be seen as another type (Unsafe.As, MemoryMarshal.Cast), so a field read through a slot holding a managed
// pointer is read again after any store to an element, a field, a static or through another pointer that may hold what
// the field does: a number's store leaves a reference and a reference's a number. A class's field is read again only
// after a store through a pointer. A store through a pointer leaves the other fields read through the same pointer, and
// a field read through a slot holding a value is changed only by the slot's own stores.
// The stores take a value, as `= default` initializes in place (initobj), which changes every field. A `ref int` read
// is an indirect load by the time the reuser runs, which it never reuses, so those rows pin the reads that remain.
public sealed class FieldLoadReuseOverwriteTests
{
    [Theory]
    [InlineData("var x = r.A; pairs[0] = p; return x + r.A;", 2)]
    [InlineData("var x = r.A; box.Inner = p; return x + r.A;", 2)]
    [InlineData("var s = Holder.S; var x = r.A; Holder.P = p; return s + x + r.A;", 2)]
    [InlineData("var x = r.A; ints[0] = 3; return x + r.A;", 2)]
    [InlineData("var x = r.A; box.Count = 3; return x + r.A;", 2)]
    [InlineData("var x = i.GetHashCode(); ints[0] = 3; return x + i.GetHashCode();", 2)]
    [InlineData("var x = i.GetHashCode(); box.Count = 3; return x + i.GetHashCode();", 2)]
    [InlineData("var x = i.GetHashCode(); pairs[0] = p; return x + i.GetHashCode();", 2)]
    [InlineData("var x = w.Value; wrappers[0] = wrapper; return x + w.Value;", 2)]
    [InlineData("var x = w.Value; ints[0] = 3; return x + w.Value;", 2)]
    [InlineData("var x = r.A; w.Value = 3; return x + r.A;", 2)]
    [InlineData("var x = i.GetHashCode(); w.Value = 3; return x + i.GetHashCode();", 2)]
    [InlineData("var x = node.X; pairs[0] = p; return x + node.X;", 1)]
    [InlineData("var x = node.X; ints[0] = 3; return x + node.X;", 1)]
    [InlineData("var x = node.X; w.Value = 3; return x + node.X;", 2)]
    [InlineData("var x = node.X; pairs[0].B = 3; return x + node.X;", 1)]
    [InlineData("var x = node.X; box.Inner.B = 3; return x + node.X;", 1)]
    [InlineData("var x = r.A; r.B = 3; return x + r.A;", 1)]
    [InlineData("var x = p.A; w.Value = 3; return x + p.A;", 1)]
    [InlineData("var x = r.A; grid[0, 0] = p; return x + r.A;", 2)]
    [InlineData("var x = r.A; nodes[0] = node; return x + r.A;", 1)]
    [InlineData("var x = q.A; pairs[0] = p; return x + q.A;", 2)]
    [InlineData("var x = p.A; pairs[0] = pairs[1]; return x + p.A;", 1)]
    [InlineData("var k = ints[0]; var x = r.A; k = x + 1; return x + r.A + k;", 1)]
    public void WholeStoresKeepTheReadsTheyMayChange(string statement, int reads)
    {
        var body = Probe(statement);

        Assert.Equal(reads, body.Instructions.Count(static instruction =>
            instruction.Operation is CilOperation.LoadField or CilOperation.LoadObject));
    }

    private static CilMethodBody Probe(string statement)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("FieldLoadReuseOverwrite", $$"""
            using System.Runtime.CompilerServices;

            public struct Pair
            {
                public int A;
                public int B;
            }

            public struct Wrapper<T>
            {
                public T Value;
            }

            public sealed class Node
            {
                public int X;
            }

            public sealed class Box
            {
                public Pair Inner;
                public int Count;
            }

            public static class Holder
            {
                public static int S;
                public static Pair P;
            }

            public static class EntryPoint
            {
                public static int Run(int count)
                {
                    Holder.S = count;
                    Holder.P = new Pair { A = count };
                    var pairs = new[] { new Pair { A = count } };
                    var ints = new[] { count };
                    var wrappers = new[] { new Wrapper<int> { Value = count } };
                    var grid = new Pair[1, 1];
                    var node = new Node { X = count };
                    return Probe(ref pairs[0], ref ints[0], ref wrappers[0], pairs, ints, wrappers,
                        new Box { Count = count }, node, grid, new[] { node }, pairs[0], pairs[0], wrappers[0]);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Probe(ref Pair r, ref int i, ref Wrapper<int> w, Pair[] pairs, int[] ints,
                    Wrapper<int>[] wrappers, Box box, Node node, Pair[,] grid, Node[] nodes, in Pair q, Pair p,
                    Wrapper<int> wrapper)
                {
                    {{statement}}
                }
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O3));
        return compilation.Program.Methods.Values.Single(m => m.Method.Definition.LoopTwinOf is null && m.Method.Definition.Name == "Probe").Body;
    }
}
