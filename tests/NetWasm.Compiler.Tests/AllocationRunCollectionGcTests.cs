// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Tests.Correctness;

namespace NetWasm.Compiler.Tests;

// Compiled code takes small objects from the collector's allocation runs without calling in: inline at O1-O3, through
// the runtime's run fast path at O0 and Oz. Compact gives a taken slot its header and start bit only when the run is
// formatted (on refill, at a collection's start and before a query resolves an address), so every collection here
// meets runs of every size class, traced and untraced, holding slots taken and not yet formatted. Some of those
// objects are reachable only through others taken from runs just before; the rest die and their memory is reused.
// Explicit collections, collections the heap's growth starts on its own, and reuse after the whole graph is dropped
// must each keep every survivor's fields as written, as on desktop .NET; identity hashes, weak references and the
// allocated byte count hold across them too.
public sealed class AllocationRunCollectionGcTests(CorrectnessTestRunner runner)
{
    internal const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace AllocationRunCollectionFixture;

        public sealed class Cell { public int Value; }

        public sealed class Pair { public long First; public long Second; }

        public sealed class Wide { public long A; public long B; public long C; public long D; public long E; public long F; public long G; }

        public sealed class Node { public Node? Next; public int Value; }

        public sealed class Branch
        {
            public object? Left;
            public object? Right;
            public string? Label;
            public int Value;
            public long Weight;
        }

        public static class EntryPoint
        {
            private static Node? s_chain;
            private static Branch? s_tree;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Collect() => GC.Collect();

            // Which steps link their objects into what survives.
            private static bool Kept(int index) =>
                index < 1500 ? index % 3 == 0 : index < 3000 ? index % 5 == 0 : index < 1_000_000 ? index % 1000 == 0 : true;

            // Each step takes one object of every size from its run; a kept step links them in, the others die.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Grow(int start, int count)
            {
                for (var index = start; index < start + count; index++)
                {
                    var cell = new Cell { Value = index };
                    var pair = new Pair { First = index, Second = -index };
                    var wide = new Wide { A = index, G = index * 7L };
                    var node = new Node { Value = index };
                    var text = new string((char)('a' + index % 26), 1 + index % 40);
                    var bytes = new byte[1 + index % 300];
                    bytes[^1] = (byte)index;
                    var branch = new Branch { Left = pair, Right = wide, Label = text, Value = index, Weight = cell.Value };
                    if (Kept(index))
                    {
                        node.Next = s_chain;
                        s_chain = node;
                        branch.Left = new object?[] { pair, cell, bytes, s_tree };
                        s_tree = branch;
                    }
                }
            }

            private static int Expected(int start, int end)
            {
                var count = 0;
                for (var index = start; index < end; index++) if (Kept(index)) count++;
                return count;
            }

            // Every survivor holds what its step wrote, newest first, and there are as many as the steps kept.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Check(int expected)
            {
                var count = 0;
                var previous = int.MaxValue;
                for (var node = s_chain; node is not null; node = node.Next)
                {
                    if (node.Value >= previous || !Kept(node.Value)) return 1;
                    previous = node.Value;
                    count++;
                }
                if (count != expected) return 2;
                count = 0;
                previous = int.MaxValue;
                for (var branch = s_tree; branch is not null; count++)
                {
                    var value = branch.Value;
                    if (value >= previous || !Kept(value) || branch.Weight != value) return 3;
                    previous = value;
                    var label = branch.Label!;
                    if (label.Length != 1 + value % 40 || label[0] != (char)('a' + value % 26) || label[^1] != label[0]) return 4;
                    if (branch.Right is not Wide wide || wide.A != value || wide.G != value * 7L || wide.D != 0) return 5;
                    if (branch.Left is not object?[] parts || parts.Length != 4) return 6;
                    if (parts[0] is not Pair pair || pair.First != value || pair.Second != -value) return 7;
                    if (parts[1] is not Cell cell || cell.Value != value) return 8;
                    if (parts[2] is not byte[] bytes || bytes.Length != 1 + value % 300 || bytes[^1] != (byte)value) return 9;
                    if (bytes.Length > 1 && bytes[0] != 0) return 10;
                    branch = parts[3] as Branch;
                }
                return count == expected ? 0 : 11;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static WeakReference Dropped(int value) => new(new Node { Value = value });

            public static int Run(int input)
            {
                s_chain = null;
                s_tree = null;
                // Collections while every class's run holds slots taken since it was last formatted.
                Grow(0, 1500);
                if (Check(Expected(0, 1500)) is var first and not 0) return -100 - first;
                Collect();
                if (Check(Expected(0, 1500)) is var second and not 0) return -200 - second;
                Grow(1500, 1500);
                Collect();
                if (Check(Expected(0, 3000)) is var third and not 0) return -300 - third;
                // Past every collector's minimum budget (some 400 bytes a step, about 9 MB in all): collections start
                // on their own in the middle of steps. Under GC stress every allocation collects and traces what
                // survives, so the steps and what they keep stay few enough to run in the test's time.
                for (var round = 0; round < 20; round++) Grow(3000 + round * 1000, 1000);
                if (Check(Expected(0, 23_000)) is var fourth and not 0) return -400 - fourth;
                // Hashes, weak references and the allocated byte count across a collection of objects just taken.
                var held = new Node { Value = input };
                var hash = RuntimeHelpers.GetHashCode(held);
                var live = new WeakReference(held);
                var dead = Dropped(input);
                var allocated = GC.GetTotalAllocatedBytes(true);
                var more = new Pair[100];
                for (var index = 0; index < more.Length; index++) more[index] = new Pair { First = index };
                if (GC.GetTotalAllocatedBytes(true) <= allocated) return -501;
                Collect();
                if (RuntimeHelpers.GetHashCode(held) != hash) return -502;
                if (!live.IsAlive || dead.IsAlive) return -503;
                for (var index = 0; index < more.Length; index++) if (more[index].First != index) return -504;
                // Everything dropped and collected: the memory serves every size again.
                s_chain = null;
                s_tree = null;
                Collect();
                Grow(1_000_000, 2000);
                if (Check(Expected(1_000_000, 1_002_000)) is var fifth and not 0) return -600 - fifth;
                Collect();
                if (Check(Expected(1_000_000, 1_002_000)) is var sixth and not 0) return -700 - sixth;
                GC.KeepAlive(held);
                return input + 1;
            }
        }
        """;

    [Theory]
    [InlineData("Debug-Wasm32-Direct-Linked", FinalWasmOptimization.None)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.None)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.O1)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.O3)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.Oz)]
    [InlineData("Release-Wasm64-Direct-Linked", FinalWasmOptimization.O3)]
    public void SurvivorsOfRunsCollectedBeforeTheyAreFormattedKeepTheirFields(string cell, FinalWasmOptimization optimization)
    {
        var fixture = new CorpusFixture("AllocationRunCollectionFixture", "AllocationRunCollectionFixture", Source, [41])
        {
            CaseId = "collector.allocation-run-collection",
            ExpectedReturnValue = 42,
            RequiredRuntimeCapabilities =
                OracleRuntimeCapabilities.GarbageCollection | OracleRuntimeCapabilities.WeakReferenceClearing,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            ExposesLegacyTrace = false,
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare survivors of collections that meet allocation runs not yet formatted against the desktop runtime.",
            Optimization = optimization,
        };
        runner.Run(fixture);
    }
}
