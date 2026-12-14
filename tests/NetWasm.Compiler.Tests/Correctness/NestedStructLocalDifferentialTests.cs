// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Struct locals with struct fields, which the optimizer splits a level per round, against desktop .NET: one cleared,
// built field by field and returned whole; read from an argument and passed whole to calls; its nested field cleared
// in a copy; a ref local to its nested field written through, and one that may point at either of two locals; element
// copies out of an array stored back; stored whole into an object's field; copied along a chain; nested two deep with
// a narrow field; passed to inlined helpers by value and by reference; summed in a loop; and holding strings across
// allocations and a collection.
public sealed class NestedStructLocalDifferentialTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization, string> Cases()
    {
        var cases = new TheoryData<FinalWasmOptimization, string>();
        foreach (var optimization in (FinalWasmOptimization[])[FinalWasmOptimization.None, FinalWasmOptimization.O1,
                     FinalWasmOptimization.O3, FinalWasmOptimization.Oz])
        {
            cases.Add(optimization, "Release-Wasm32-Direct-Linked");
            cases.Add(optimization, "Debug-Wasm32-Direct-Linked");
        }
        // References are 64-bit there.
        cases.Add(FinalWasmOptimization.None, "Release-Wasm64-Direct-Linked");
        cases.Add(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked");
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void NestedStructLocalsMatchDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new CorpusFixture("NestedStructLocals", "NetWasm.Correctness.NestedStructLocals", Source, [0, 1, 2, 3])
        {
            CaseId = "structs.nested-struct-locals",
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare struct locals with struct fields, split a level per round, with desktop .NET.",
            Optimization = optimization,
        });

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.NestedStructLocals;

        public struct Inner
        {
            public int A;
            public long B;
            public string? Name;
        }

        public struct Outer
        {
            public Inner In;
            public int C;
        }

        public struct Deep
        {
            public Outer O;
            public byte Tag;
        }

        public sealed class Box
        {
            public Outer Value;
        }

        public static class EntryPoint
        {
            private static int _trace = 17;

            private static void Mark(int value) => _trace = unchecked(_trace * 31 + value);

            private static void Mark(string? value) => Mark(value?.Length ?? -7);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Outer Make(int i)
            {
                Outer o = default;
                o.In.A = i;
                o.In.B = i * 3L;
                o.In.Name = i.ToString();
                o.C = i + 1;
                return o;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(Outer o) => o.In.A + (int)o.In.B + o.C + (o.In.Name?.Length ?? 0);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Cleared(int i)
            {
                var o = Make(i);
                var copy = o;
                copy.In = default;
                return copy.In.A + o.In.A + copy.C + (copy.In.Name is null ? 1 : 2);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ViaRef(int i)
            {
                var o = Make(i);
                ref var inner = ref o.In;
                inner.A += 5;
                inner.B--;
                return o.In.A + (int)inner.B + o.C;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EitherRef(int i)
            {
                var x = Make(i);
                var y = Make(i * 2);
                ref var pick = ref (i % 2 == 0 ? ref x.In : ref y.In);
                pick.A = 100;
                return x.In.A + y.In.A;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Elements(Outer[] items)
            {
                var sum = 0;
                for (var i = 0; i < items.Length; i++)
                {
                    var e = items[i];
                    sum += e.In.A + e.C;
                    e.In.A++;
                    items[i] = e;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Stored(Box box, int i)
            {
                var o = Make(i);
                o.In.B = -o.In.B;
                box.Value = o;
                return (int)box.Value.In.B + box.Value.C;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Chain(Outer[] items)
            {
                var x = items[0];
                var y = x;
                var z = y;
                z.In.A += 7;
                return z.In.A * 3 + x.In.A + y.C;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Passed(int i)
            {
                var o = Make(i);
                var first = Sum(o);
                o.C = -o.C;
                return first + Sum(o);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Deeper(int i)
            {
                Deep d = default;
                d.O.In.A = i;
                d.O.C = i * 2;
                d.Tag = unchecked((byte)(i + 250));
                var e = d;
                e.O.In.A++;
                e.Tag += 7;
                return e.O.In.A + d.O.In.A + e.O.C + e.Tag + d.Tag;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Kept(int n)
            {
                var first = Make(n);
                var list = new List<string>();
                var total = 0;
                for (var i = 0; i < 200; i++)
                {
                    var o = Make(i);
                    list.Add(new string('x', i % 7) + o.In.Name);
                    total += o.In.Name!.Length;
                }
                return total + first.In.Name!.Length + list[^1].Length;
            }

            private static Inner Shift(Inner inner, int by)
            {
                inner.A += by;
                return inner;
            }

            private static void Bump(ref Inner inner) => inner.B += 11;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Inlined(int i)
            {
                var o = Make(i);
                o.In = Shift(o.In, 4);
                Bump(ref o.In);
                return o.In.A + (int)o.In.B;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Looped(Outer[] items)
            {
                var total = default(Outer);
                foreach (var item in items)
                {
                    total.In.B += item.In.A;
                    total.C ^= item.C;
                }
                return total.In.B + total.C;
            }

            public static int Trace() => _trace;

            public static int Run(int input)
            {
                _trace = 17;
                var made = Make(input);
                Mark(Sum(made));
                Mark(made.In.Name);
                Mark(Cleared(input + 3));
                Mark(ViaRef(input));
                Mark(EitherRef(input));
                Mark(EitherRef(input + 1));
                var items = new Outer[5 + input];
                for (var i = 0; i < items.Length; i++) items[i] = Make(i * 7 - input);
                Mark(Elements(items));
                Mark(Elements(items));
                Mark(Elements([]));
                var box = new Box();
                Mark(Stored(box, input + 9));
                Mark(Chain(items));
                Mark(Passed(input));
                Mark(Deeper(input));
                Mark(Deeper(input + 10));
                Mark(Kept(input));
                Mark(Inlined(input));
                Mark((int)Looped(items));
                GC.Collect();
                Mark(box.Value.In.Name);
                return _trace;
            }
        }
        """;
}
