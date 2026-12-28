// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Members of a struct called through an interface, a constraint, a delegate and a default interface method, and the same on
// a class: members that return a value, a reference or a span into the struct, that fill a span the caller has, and that are
// generic. A reference into a box is read in the method that made the box and in its caller, after other calls have used the
// stack and after the next round of a loop has made its own box, and is written through.
public sealed class InterfaceMemberCorpusTests(CorrectnessTestRunner runner)
{
    // What each of the source's cases gives, by its number. The values are written here, and the desktop run is unoptimized,
    // because .NET's JIT can return an invalid reference for such calls too (dotnet/runtime#137839).
    private static readonly ImmutableArray<int> Expected =
    [
        486732992, 489595907, 488641602, 645654257, 645654257, 498558902, 645654257, 509056257,
        880413287, 486732992, 723440643, 645654257, 645654257, 645654257, 487687297, 684199407,
        486732992, 623443137, 28810316, 1707348413, -851834839, -522650350, 486732992, 486732992,
        645654257, 1526178242, 1688880528, 645691682, 810488477, 842037947, -1600620508, 181794346,
        -644368395, -319300306, -1290211100,
    ];

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AReferenceIntoAStructStaysValid(FinalWasmOptimization optimization) =>
        runner.Run(new("InterfaceMembers", "NetWasm.Correctness.InterfaceMembers", Source, [.. Enumerable.Range(0, Expected.Length)])
        {
            ExpectedReturnValues = Enumerable.Range(0, Expected.Length).ToImmutableDictionary(static selector => selector, static selector => Expected[selector]),
            UnoptimizedDesktop = true,
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Diagnostics.CodeAnalysis;
        using System.Linq;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.InterfaceMembers;

        public interface IPart
        {
            [UnscopedRef] ref int First();
            [UnscopedRef] ref readonly int Last { get; }
            [UnscopedRef] ref int this[int index] { get; }
            [UnscopedRef] Span<int> All();
            [UnscopedRef] ReadOnlySpan<int> Seen();
            [UnscopedRef] View Window();
            [UnscopedRef] void Fill(out Span<int> all);
            [UnscopedRef] void Aim(out View view);
            int Sum();
            void Add(int amount);
        }

        // It has these for every struct that has the ones above.
        public interface IWhole : IPart
        {
            [UnscopedRef] ref int Second() => ref this[1];
            [UnscopedRef] Span<int> Tail() => All().Slice(2);
            int Doubled() { ref var first = ref First(); first *= 2; return Sum(); }
        }

        public interface IText
        {
            [UnscopedRef] ref string Name();
        }

        public interface IGives<T> where T : allows ref struct
        {
            [UnscopedRef] T Give();
            [UnscopedRef] void Put(out T place);
        }

        public interface IMakes
        {
            [UnscopedRef] T Make<T>(IMaker<T> maker) where T : allows ref struct;
        }

        public interface IMaker<T> where T : allows ref struct
        {
            T From(Span<int> all);
        }

        public sealed class SpanMaker : IMaker<Span<int>>
        {
            public Span<int> From(Span<int> all) => all;
        }

        public sealed class SumMaker : IMaker<int>
        {
            public int From(Span<int> all) => all[0] + all[1] + all[2] + all[3];
        }

        public ref struct View
        {
            public ref int At;
            public int Extra;
        }

        [InlineArray(4)]
        public struct Four
        {
            private int _element;
        }

        public struct Fields : IWhole, IGives<Span<int>>, IGives<int>, IMakes
        {
            private int _a, _b, _c, _d;

            public Fields(int value) { _a = value; _b = value + 1; _c = value + 2; _d = value + 3; }

            [UnscopedRef] public ref int First() => ref _a;
            [UnscopedRef] public ref readonly int Last => ref _d;
            [UnscopedRef] public ref int this[int index] => ref All()[index];
            [UnscopedRef] public Span<int> All() => MemoryMarshal.CreateSpan(ref _a, 4);
            [UnscopedRef] public ReadOnlySpan<int> Seen() => MemoryMarshal.CreateReadOnlySpan(ref _a, 4);
            [UnscopedRef] public View Window() => new View { At = ref _b, Extra = _c };
            [UnscopedRef] public void Fill(out Span<int> all) => all = MemoryMarshal.CreateSpan(ref _a, 4);
            [UnscopedRef] public void Aim(out View view) => view = new View { At = ref _c, Extra = _d };
            public int Sum() => _a * 1000 + _b * 100 + _c * 10 + _d;
            public void Add(int amount) { _a += amount; _d -= amount; }
            [UnscopedRef] Span<int> IGives<Span<int>>.Give() => All();
            [UnscopedRef] void IGives<Span<int>>.Put(out Span<int> place) => place = All();
            int IGives<int>.Give() => Sum();
            void IGives<int>.Put(out int place) => place = Sum();
            [UnscopedRef] public T Make<T>(IMaker<T> maker) where T : allows ref struct => maker.From(All());
        }

        public struct Inline : IPart
        {
            private Four _four;

            public Inline(int value) { for (var index = 0; index < 4; index++) _four[index] = value + index * 3; }

            [UnscopedRef] public ref int First() => ref _four[0];
            [UnscopedRef] public ref readonly int Last => ref _four[3];
            [UnscopedRef] public ref int this[int index] => ref _four[index];
            [UnscopedRef] public Span<int> All() => _four;
            [UnscopedRef] public ReadOnlySpan<int> Seen() => _four;
            [UnscopedRef] public View Window() => new View { At = ref _four[1], Extra = _four[2] };
            [UnscopedRef] public void Fill(out Span<int> all) => all = _four;
            [UnscopedRef] public void Aim(out View view) => view = new View { At = ref _four[2], Extra = _four[3] };
            public int Sum() => _four[0] * 1000 + _four[1] * 100 + _four[2] * 10 + _four[3];
            public void Add(int amount) => _four[1] += amount;
        }

        public struct Text : IText
        {
            private string _name;

            public Text(string name) => _name = name;

            [UnscopedRef] public ref string Name() => ref _name;
        }

        public sealed class Cell
        {
            public int Value;
            private Four _four;

            public Cell(int value) { Value = value; for (var index = 0; index < 4; index++) _four[index] = value + index; }

            public ref int First() => ref Value;
            public Span<int> All() => _four;
        }

        public delegate ref int Finds();
        public delegate Span<int> Spans();

        public static class EntryPoint
        {
            private static readonly int[] s_inputs = [0, 1, 7, -3, 1000];

            public static int Run(int selector)
            {
                var hash = 17u;
                foreach (var input in s_inputs) hash = hash * 31 + (uint)Case(selector, input);
                return (int)hash;
            }

            public static int Trace() => 0;

            private static int Case(int selector, int input)
            {
                switch (selector)
                {
                    case 0: { ref var first = ref First(input); Use(5); return first; }
                    case 1: { ref readonly var last = ref Last(input); Use(5); return last; }
                    case 2: { ref var at = ref At(input, 2); Use(5); return at; }
                    case 3: { var all = All(input); Use(5); return Read(all); }
                    case 4: { var seen = Seen(input); Use(5); return Read(seen); }
                    case 5: { var view = Window(input); Use(5); return view.At * 10 + view.Extra; }
                    case 6: { var all = Filled(input); Use(5); return Read(all); }
                    case 7: { var view = Aimed(input); Use(5); return view.At * 10 + view.Extra; }
                    case 8: { var all = InlineAll(input); Use(5); return Read(all); }
                    case 9: { ref var first = ref InlineFirst(input); Use(5); return first; }
                    case 10: { ref var name = ref Name("n" + input); Use(5); return Length(name, input); }
                    case 11: { var all = Given(input); Use(5); return Read(all); }
                    case 12: { var all = Put(input); Use(5); return Read(all); }
                    case 13: { var all = Made(input); Use(5); return Read(all); }
                    case 14: { ref var second = ref Second(input); Use(5); return second; }
                    case 15: { var tail = Tail(input); Use(5); return tail[0] * 100 + tail[1]; }
                    case 16: { ref var first = ref Held(input); Use(5); return first; }
                    case 17: return TwoHeld(input);
                    case 18: return InLoop(input);
                    case 19: return SpansInLoop(input);
                    case 20: { var sum = 0; for (var index = 0; index < 4; index++) sum = sum * 3 + Written(ref First(input + index), index); return sum; }
                    case 21: { var list = new List<int> { 1, 2, 3 }; var all = BesideQuery(list, input); Use(5); return Read(all); }
                    case 22: { ref var first = ref FirstOfAny(new Fields(input)); Use(5); return first; }
                    case 23: { ref var first = ref FromDelegate(input); Use(5); return first; }
                    case 24: { var all = SpanFromDelegate(input); Use(5); return Read(all); }
                    case 25: return Classes(input);
                    case 26: return ClassesInLoop(input);
                    case 27: { ref var first = ref ClassFirst(input); Use(5); return first + Read(ClassAll(input)); }
                    case 28: return ((IPart)new Fields(input)).Sum() + ((IGives<int>)new Fields(input)).Give() + ((IMakes)new Fields(input)).Make(new SumMaker());
                    case 29: { ((IGives<int>)new Fields(input)).Put(out var place); return place + ((IWhole)new Fields(input)).Doubled(); }
                    case 30: return OfAny(new Fields(input)) + OfAny(new Inline(input));
                    case 31: return NamesInLoop(input);
                    case 32: return Kept(input);
                    case 33: return Local(input);
                    default: return TwoBesideQuery([1, 2, 3], input);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref int First(int value) => ref ((IPart)new Fields(value)).First();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref readonly int Last(int value) => ref ((IPart)new Fields(value)).Last;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref int At(int value, int index) => ref ((IPart)new Fields(value))[index];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Span<int> All(int value) => ((IPart)new Fields(value)).All();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ReadOnlySpan<int> Seen(int value) => ((IPart)new Fields(value)).Seen();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static View Window(int value) => ((IPart)new Fields(value)).Window();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Span<int> Filled(int value) { ((IPart)new Fields(value)).Fill(out var all); return all; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static View Aimed(int value) { ((IPart)new Fields(value)).Aim(out var view); return view; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Span<int> InlineAll(int value) => ((IPart)new Inline(value)).All();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref int InlineFirst(int value) => ref ((IPart)new Inline(value)).First();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref string Name(string name) => ref ((IText)new Text(name)).Name();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Span<int> Given(int value) => ((IGives<Span<int>>)new Fields(value)).Give();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Span<int> Put(int value) { ((IGives<Span<int>>)new Fields(value)).Put(out var place); return place; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Span<int> Made(int value) => ((IMakes)new Fields(value)).Make(new SpanMaker());

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref int Second(int value) => ref ((IWhole)new Fields(value)).Second();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Span<int> Tail(int value) => ((IWhole)new Fields(value)).Tail();

            // The struct is boxed in another method, and the box is in a local.
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static IPart Make(int value) => new Fields(value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref int Held(int value) { var part = Make(value); return ref part.First(); }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoHeld(int value)
            {
                var part = Make(value);
                ref var first = ref part.First();
                var all = part.All();
                part = Make(value + 100);
                part.First()++;
                return first * 1000 + part.First() + all[3];
            }

            // Each round's reference is still its own when the next one is there.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InLoop(int value)
            {
                ref var kept = ref ((IPart)new Fields(1)).First();
                var sum = 0;
                for (var index = 0; index < 5; index++)
                {
                    ref var first = ref ((IPart)new Fields(value + index)).First();
                    sum = sum * 10 + kept;
                    kept = ref first;
                }
                return sum * 100 + kept;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SpansInLoop(int value)
            {
                Span<int> kept = default;
                var sum = 0;
                for (var index = 0; index < 5; index++)
                {
                    ((IPart)new Fields(value + index)).Fill(out var all);
                    if (index > 0) sum = sum * 7 + Read(kept);
                    kept = all;
                    kept[2] = index;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Written(ref int place, int value)
            {
                Span<int> values = stackalloc int[16];
                values.Clear();
                place = 77 + value;
                var sum = place;
                foreach (var item in values) sum += item;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Span<int> BesideQuery(List<int> list, int value)
            {
                var sum = 0;
                foreach (var item in list.Where(item => item > 1).Select(item => item + 1)) sum += item;
                var part = Make(value + sum);
                return part.All();
            }

            // The first box's reference still names the first after the second is stored in the same variable.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoBesideQuery(List<int> list, int value)
            {
                var sum = 0;
                foreach (var item in list.Where(item => item > 1).Select(item => item + 1)) sum += item;
                var part = Make(value + sum);
                ref var first = ref part.First();
                part = Make(value + 100);
                return first * 1000 + part.First();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref int FirstOfAny<T>(T value) where T : struct, IPart => ref ((IPart)value).First();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref int FromDelegate(int value) { Finds finds = ((IPart)new Fields(value)).First; return ref finds(); }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Span<int> SpanFromDelegate(int value) { Spans spans = new Fields(value).All; return spans(); }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Classes(int value)
            {
                ref var first = ref new Cell(value).Value;
                ref var second = ref new Cell(value + 50).First();
                first++;
                return first * 1000 + second;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ClassesInLoop(int value)
            {
                ref var kept = ref new Cell(1).Value;
                Span<int> all = default;
                var sum = 0;
                for (var index = 0; index < 5; index++)
                {
                    var cell = new Cell(value + index);
                    sum = sum * 10 + kept + (index > 0 ? all[1] : 0);
                    kept = ref cell.Value;
                    all = cell.All();
                }
                return sum * 100 + kept;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref int ClassFirst(int value) => ref new Cell(value).First();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Span<int> ClassAll(int value) => new Cell(value).All();

            // Called on the value itself: what the members change stays, and a reference is into it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OfAny<T>(T value) where T : struct, IPart
            {
                ref var first = ref value.First();
                value.Add(3);
                first += 5;
                var copy = value;
                copy.Add(1);
                return value.Sum() + first * 7 + copy.Sum() + Read(value.All());
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NamesInLoop(int value)
            {
                ref var kept = ref ((IText)new Text("first")).Name();
                var sum = 0;
                for (var index = 0; index < 5; index++)
                {
                    ref var name = ref ((IText)new Text("name" + (value + index))).Name();
                    sum = sum * 31 + Length(kept, index);
                    kept = ref name;
                }
                return sum * 31 + kept.Length;
            }

            // One box called again and again keeps what its members change.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Kept(int value)
            {
                IPart part = new Fields(value);
                for (var index = 0; index < 4; index++) { part.Add(index); part.First() += 2; }
                var all = part.All();
                part.Add(1);
                return part.Sum() + Read(all);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Local(int value)
            {
                var fields = new Fields(value);
                IPart part = fields;
                part.Add(9);
                ref var first = ref fields.First();
                first++;
                return fields.Sum() * 3 + part.Sum();
            }

            private static int Read(ReadOnlySpan<int> all) => all[0] * 1000 + all[1] * 100 + all[2] * 10 + all[3];

            private static int Length(string name, int salt) { GC.Collect(); return name.Length * 100 + name[^1] + salt; }

            // Uses the part of the stack that methods which have returned had.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Use(int depth)
            {
                Span<int> values = stackalloc int[64];
                values.Fill(0x5a5a5a5a);
                return depth == 0 ? values[3] : Use(depth - 1) + values[depth];
            }
        }
        """;
}
