// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Every kind of static field that holds a reference is in the program's static root table (StaticRootTableBuilder), under
// GC stress (a collection at every allocation): a field the table lacks holds a freed object, or a moved one's old place.
public sealed class StaticRootTableGcTests(CorrectnessTestRunner runner)
{
    // References of their own, in a struct, twice at one offset of an overlapping struct, and in generic statics; each
    // is the only one to its object while other objects are allocated over whatever a collection freed.
    [Fact]
    public void EveryStaticReferenceKeepsItsObject() =>
        runner.Run(new("StaticRootTable", "StaticRootTable", Source, [42])
        {
            ExpectedReturnValue = 42,
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection,
            Matrix = new(CorpusMatrixProfile.Extended, Backend: CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        namespace StaticRootTable;

        public sealed class Node(int value)
        {
            public readonly int Value = value;
        }

        public struct Pair
        {
            public int Tag;
            public Node? First;
            public Node? Second;
        }

        // Two references share an offset, so the field has two root slots, not three.
        [StructLayout(LayoutKind.Explicit)]
        public struct Overlap
        {
            [FieldOffset(0)] public Node? First;
            [FieldOffset(0)] public Node? Alias;
            [FieldOffset(8)] public Node? Last;
        }

        public static class Of<T>
        {
            public static Node? Kept;
        }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            private static Node? s_plain;
            private static Pair s_pair;
            private static Overlap s_overlap;
            private static Node?[]? s_array;

            public static int Run(int input)
            {
                Fill();
                var decoys = 0;
                for (var round = 0; round < 8; round++) decoys += Churn(round);
                GC.Collect();
                var sum = s_plain!.Value + s_pair.First!.Value + s_pair.Second!.Value + s_overlap.Alias!.Value +
                    s_overlap.Last!.Value + s_array![1]!.Value + Of<int>.Kept!.Value + Of<string>.Kept!.Value;
                return sum == 36 && decoys == -128 && s_pair.Tag == 9 ? input : sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fill()
            {
                s_plain = new Node(1);
                s_pair = new Pair { Tag = 9, First = new Node(2), Second = new Node(3) };
                s_overlap.First = new Node(4);
                s_overlap.Last = new Node(5);
                s_array = [null, new Node(6)];
                Of<int>.Kept = new Node(7);
                Of<string>.Kept = new Node(8);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Churn(int round)
            {
                var decoys = new Node[16];
                for (var index = 0; index < decoys.Length; index++) decoys[index] = new Node(-1);
                return decoys[round].Value * decoys.Length;
            }
        }
        """;
}
