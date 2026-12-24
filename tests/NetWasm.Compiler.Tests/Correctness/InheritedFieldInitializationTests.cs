// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A type in the middle of a chain, only ever made as a type derived from it, whose constructor leaves a field null: the
// field is null until something sets it, also where that constructor is inlined into the derived type's.
public sealed class InheritedFieldInitializationTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AFieldTheMiddleConstructorLeavesNullIsNull(FinalWasmOptimization optimization) =>
        runner.Run(new($"InheritedField{optimization}", "NetWasm.Correctness.InheritedFields", Source, [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12])
        {
            Optimization = optimization,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.InheritedFields;

        public abstract class Root
        {
            public readonly int Id;
            [MethodImpl(MethodImplOptions.NoInlining)]
            protected Root(int id) { Id = id * 3; }
        }

        public sealed class Node { public long First; public int Value; public object Held; }

        // Sets none of its fields.
        public class Unset : Root
        {
            public Node Next;
            public int[] Items;
            public string Name;
            public Unset(int id) : base(id) { }
        }
        public sealed class UnsetLeaf : Unset
        {
            public readonly int[] Own;
            public UnsetLeaf(int id) : base(id) { Own = new int[id & 3]; }
        }

        // Sets its field on one path.
        public class Sometimes : Root
        {
            public int[] Items;
            public Sometimes(int id) : base(id) { if (id > 5) Items = new int[id]; }
        }
        public sealed class SometimesLeaf : Sometimes
        {
            public SometimesLeaf(int id) : base(id) { }
        }

        // Two types in the middle, each with a field; the lower one sets its own.
        public class Upper : Root
        {
            public int[] First;
            public Upper(int id) : base(id) { }
        }
        public class Lower : Upper
        {
            public int[] Second;
            public Lower(int id) : base(id) { Second = new int[id + 1]; }
        }
        public sealed class LowerLeaf : Lower
        {
            public LowerLeaf(int id) : base(id) { }
        }

        public static class EntryPoint
        {
            private static int calls;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Length(Unset value) => value.Items.Length;
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NameLength(Unset value) => value.Name.Length;
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Element(Sometimes value, int index) => value.Items[index];
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Both(Upper value) => value.First.Length;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Read(Unset value) => value.Next.Value;
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Write(Unset value, int n) { value.Next.Value = n; return n; }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Link(Unset value, int n) => value.Next = new Node { Value = n };

            // The usual lazy field.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[] Lazy(Unset value)
            {
                if (value.Items == null) { calls++; value.Items = new int[value.Id + 2]; }
                return value.Items;
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fill(Unset value, int n) { value.Items = new int[n]; value.Name = "name" + n; }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fill(Upper value, int n) => value.First = new int[n];

            private static int Caught(Func<int> action)
            {
                try { return action(); }
                catch (NullReferenceException) { return -7; }
                catch (IndexOutOfRangeException) { return -8; }
            }

            public static int Run(int input)
            {
                var unset = new UnsetLeaf(input);
                var hash = unset.Own.Length + unset.Id * 31;
                switch (input)
                {
                    case 0: return hash * 31 + Caught(() => Length(unset));
                    case 1: return hash * 31 + Caught(() => NameLength(unset));
                    case 2: return hash * 31 + Lazy(unset).Length + Lazy(unset).Length;
                    case 3: Fill(unset, 4); return hash * 31 + Caught(() => Length(unset)) * 100 + Caught(() => NameLength(unset));
                    case 4: case 6: { var some = new SometimesLeaf(input); return hash * 31 + Caught(() => Element(some, 2)); }
                    case 5: { var lower = new LowerLeaf(input); return hash * 31 + Caught(() => Both(lower)) * 100 + lower.Second.Length; }
                    case 7: { var lower = new LowerLeaf(input); Fill(lower, 9); return hash * 31 + Caught(() => Both(lower)) * 100 + lower.Second.Length; }
                    case 8: { var some = new SometimesLeaf(input); return hash * 31 + Caught(() => Element(some, 9)); }
                    case 10: return hash * 31 + Caught(() => Read(unset));
                    case 11: return hash * 31 + Caught(() => Write(unset, 5));
                    case 12: Link(unset, 6); return hash * 31 + Caught(() => Read(unset)) * 100 + Caught(() => Write(unset, 7)) + unset.Next.Value;
                    default: return hash * 31 + (unset.Items is null ? 1 : 2) + (unset.Name is null ? 10 : 20);
                }
            }

            public static int Trace() => calls;
        }
        """;
}
