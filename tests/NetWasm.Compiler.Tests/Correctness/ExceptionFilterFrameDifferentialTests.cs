// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Exception filters against desktop .NET. A filter that makes structs of its own, in methods with struct arguments and
// locals, leaves the method's arguments and locals as they were, for the rest of the filter and for the handler. What a
// filter throws makes it false: a catch between the throw and the filter never sees it, and a catch the filter enters
// itself does. The exception being filtered stays alive while the filter handles others and collects. A struct argument
// read only where the method starts is none of the filter's, whatever its first field holds.
public sealed class ExceptionFilterFrameDifferentialTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization, string> Cases()
    {
        var cases = new TheoryData<FinalWasmOptimization, string>();
        foreach (var optimization in (FinalWasmOptimization[])[FinalWasmOptimization.None, FinalWasmOptimization.O0,
                     FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz])
        {
            cases.Add(optimization, "Release-Wasm32-Direct-Linked");
            cases.Add(optimization, "Debug-Wasm32-Direct-Linked");
        }
        cases.Add(FinalWasmOptimization.None, "Release-Wasm64-Direct-Linked");
        cases.Add(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked");
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void FiltersMatchDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new CorpusFixture(
            "ExceptionFilterFrames", "NetWasm.Correctness.ExceptionFilterFrames", Source, [.. Enumerable.Range(0, 54)])
        {
            CaseId = "exceptions.filter-frames",
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare what a filter leaves of its method's values, and where its exceptions go, with desktop .NET.",
            Optimization = optimization,
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ExceptionFilterFrames;

        public struct Named { public string? Name; public int Id; }
        public struct Wide { public string? First; public long Number; public string? Second; public int Id; }
        public struct Counted { public int Count; public string? Name; }
        public struct Long { public long Number; public string? Name; }
        public struct Weighted { public double Weight; public string? Name; public int Id; }
        public struct Whole { public long High; public long Low; public int Id; public Whole(int id) { High = id; Low = -id; Id = id; } }
        public struct Labeled { public string Label; public int Id; public Labeled(int id) { Label = "l" + id; Id = id; } }

        public static class Holder<T> { public static readonly int Value = EntryPoint.FailStatic(); }

        public static class EntryPoint
        {
            private static readonly int[] Three = new int[3];
            private static int _trace;
            private static object? _kept;

            public static int Trace() => _trace;

            private static void Mark(int value)
            {
                _kept = new string('m', value & 15);
                _trace = unchecked(_trace * 31 + value);
            }

            private static void Mark(string? value)
            {
                if (value is null) { Mark(-1); return; }
                foreach (var letter in value) Mark(letter);
            }

            [MethodImpl(MethodImplOptions.NoInlining)] private static Named MakeNamed(int id) => new() { Name = "s" + id, Id = id };
            [MethodImpl(MethodImplOptions.NoInlining)] private static Wide MakeWide(int id) =>
                new() { First = "w" + id, Number = id, Second = "t" + id, Id = id };
            [MethodImpl(MethodImplOptions.NoInlining)] private static Whole MakeWhole(int id) => new(id);
            [MethodImpl(MethodImplOptions.NoInlining)] private static T Same<T>(T value) => value;
            [MethodImpl(MethodImplOptions.NoInlining)] private static int Sum(in Named left, in Named right) => left.Id * 3 + right.Id;
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool See(string? text, int value) { Mark(text); Mark(value); return true; }
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool Both(Named left, Named right, string text)
            { Mark(left.Name); Mark(right.Name); Mark(text); return true; }
            [MethodImpl(MethodImplOptions.NoInlining)] private static void Throw(int id) => throw new InvalidOperationException("t" + id);
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool ReadsPast(int index) => Three[index] == 0;
            [MethodImpl(MethodImplOptions.NoInlining)] internal static int FailStatic() { Mark(77); throw new IndexOutOfRangeException(); }

            // The struct argument is read before the throw; the filter makes structs, then names the other arguments.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ArgumentBesideAStruct(string text, int value, Wide wide)
            {
                try { Mark(wide.Id); Throw(1); return 0; }
                catch (Exception) when (Same(MakeNamed(8)).Id == 8 && See(text, value)) { Mark(text); return value; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ArgumentAfterStructsByReference(string text, int value, Wide wide)
            {
                try { Mark(Sum(new Named { Id = wide.Id }, new Named { Id = 1 })); Throw(2); return 0; }
                catch (Exception) when (Same(MakeNamed(8)).Id == 8 && See(text, value)) { Mark(text); return value; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StructLocalInTheBlock(string text, int value)
            {
                try { var wide = MakeWide(value); Mark(wide.First); Mark(wide.Id); Throw(3); return 0; }
                catch (Exception) when (Both(Same(MakeNamed(1)), Same(MakeNamed(2)), text) && See(text, value)) { Mark(text); return value; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StructLocalAcrossTheBlock(string text, int value, Wide wide)
            {
                var kept = MakeWide(value + 1);
                try { Mark(wide.First); Mark(kept.Id); Throw(4); return 0; }
                catch (Exception) when (Both(Same(MakeNamed(1)), Same(MakeNamed(2)), text) && See(text, value))
                { Mark(kept.First); Mark(kept.Second); Mark(wide.Second); Mark(text); return value; }
            }

            // Structs a filter constructs, by reference and by value, of references and of integers only.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StructsConstructedInTheFilter(string text, int value, Wide wide)
            {
                try { Mark(wide.First); Throw(5); return 0; }
                catch (Exception) when (Same(new Labeled(value)).Label.Length == 2 && Same(new Whole(value)).Low == -value &&
                    Sum(new Named { Name = text, Id = value }, MakeNamed(3)) == value * 3 + 3 && See(text, value))
                { Mark(text); Mark(wide.Second); return value; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnboxedInTheFilter(string text, int value, Wide wide)
            {
                try { Mark(wide.First); Throw(6); return 0; }
                catch (Exception) when (((object)Same(MakeWhole(9))) is Whole { Id: 9 } whole && See(text, (int)whole.High + value))
                { Mark(text); return value; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NumbersInTheFilter(string text, int value, Wide wide)
            {
                try { Mark(wide.First); Throw(7); return 0; }
                catch (Exception) when (Math.DivRem(value + 7, 3).Quotient == (value + 7) / 3 && ((decimal)value + 1m) > value &&
                    new DateTime(2020, 1, 1).AddDays(value).Year == 2020 && See(text, value))
                { Mark(text); return value; }
            }

            // The first filter declines after making its structs; the second and its handler still see everything.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoFilters(string text, int value, Wide wide)
            {
                try { Mark(wide.First); Throw(8); return 0; }
                catch (Exception) when (Same(MakeWhole(value)).Id != value) { return -1; }
                catch (Exception) when (Both(Same(MakeNamed(4)), MakeNamed(5), text) && See(text, value)) { Mark(wide.Second); return value; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int GenericFilter<T>(T item, int value, Wide wide) where T : notnull
            {
                try { Mark(wide.First); Throw(9); return 0; }
                catch (Exception) when (Same(MakeNamed(6)).Id == 6 && See(Same(item).ToString(), value)) { Mark(item.ToString()); return value; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Between()
            {
                try { Throw(10); return 0; }
                catch (IndexOutOfRangeException) { Mark(-100); return -100; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BetweenWithFinally()
            {
                try
                {
                    try { Throw(11); return 0; }
                    catch (IndexOutOfRangeException) { Mark(-101); return -101; }
                }
                finally { Mark(11); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FilterCallThrows(int index)
            {
                try { return Between(); }
                catch (InvalidOperationException) when (ReadsPast(index)) { return 1; }
                catch (InvalidOperationException error) { Mark(error.Message); return 2; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FilterItselfThrows(int index)
            {
                try { return BetweenWithFinally(); }
                catch (InvalidOperationException) when (Three[index] == 0) { return 1; }
                catch (InvalidOperationException error) { Mark(error.Message); return 2; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool CatchesItsOwn(int index)
            {
                try { return Three[index] == 1; }
                catch (IndexOutOfRangeException) { Mark(12); return true; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FilterCatchesItsOwn(int index)
            {
                try { return Between(); }
                catch (InvalidOperationException) when (CatchesItsOwn(index)) { return 1; }
                catch (InvalidOperationException) { return 2; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InTheSameMethod(int index)
            {
                try
                {
                    try { Throw(13); return 0; }
                    catch (IndexOutOfRangeException) { return -102; }
                }
                catch (InvalidOperationException) when (ReadsPast(index)) { return 1; }
                catch (Exception error) { Mark(error.Message); return 2; }
            }

            // The filter calls a method whose own filter throws, with catches between at both depths.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool FilterInAFilter(int index)
            {
                try { return Between() == 0; }
                catch (InvalidOperationException) when (ReadsPast(index)) { Mark(14); return true; }
                catch (InvalidOperationException) { Mark(15); return ReadsPast(index); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NestedFilters(int index)
            {
                try { return BetweenWithFinally(); }
                catch (InvalidOperationException) when (FilterInAFilter(index)) { return 1; }
                catch (InvalidOperationException) { return 2; }
            }

            // Only that one was thrown: NetWasm passes a static constructor's own exception on, where .NET wraps it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StaticConstructorUnderAFilter<T>()
            {
                try { return Holder<T>.Value; }
                catch (Exception error) when (See("static", error is InvalidOperationException ? 0 : 16)) { return 1; }
            }

            // The filter's own code throws, catches and collects while the exception it filters is in flight.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool HandlesItsOwnAndCollects(bool answer)
            {
                try { return ReadsPast(5); }
                catch (IndexOutOfRangeException) { Collect(); }
                Collect();
                return answer;
            }

            private static void Collect()
            {
                for (var count = 0; count < 200; count++) _kept = new string('k', 20 + count % 40);
                GC.Collect();
                for (var count = 0; count < 200; count++) _kept = new string('l', 20 + count % 40);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DeclinedAfterACollection(string text)
            {
                try { Throw(14); return 0; }
                catch (Exception) when (HandlesItsOwnAndCollects(false)) { return 1; }
                catch (InvalidOperationException error) { Mark(error.Message); Mark(text); return 2; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int RethrownAfterACollection(string text)
            {
                try
                {
                    try { return Between(); }
                    catch (Exception) when (HandlesItsOwnAndCollects(true)) { Mark(text); throw; }
                }
                catch (InvalidOperationException error) { Mark(error.Message); return 2; }
            }

            // Each struct is read before anything can throw or collect, and never again.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadOnlyFirst(string text, Counted counted)
            {
                try { if (counted.Count == 77) return 0; Throw(1); return 1; }
                catch (Exception) when (SeeAndCollect(text)) { Mark(text); return 2; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadOnlyFirst(string text, Long number)
            {
                try { if (number.Number == 77) return 0; Throw(1); return 1; }
                catch (Exception) when (SeeAndCollect(text)) { Mark(text); return 2; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadOnlyFirst(string text, Weighted weighted)
            {
                try { if (weighted.Id == 77) return 0; Throw(1); return 1; }
                catch (Exception) when (SeeAndCollect(text)) { Mark(text); return 2; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadOnlyFirst(string text, Named named)
            {
                try { if (named.Id == 77) return 0; Throw(1); return 1; }
                catch (Exception) when (SeeAndCollect(text)) { Mark(text); return 2; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool SeeAndCollect(string text) { Collect(); Mark(text); return true; }

            private static int Guarded(Func<int> body)
            {
                try { return body(); }
                catch (Exception error) { Mark(error is InvalidOperationException ? 17 : error is IndexOutOfRangeException ? 18 : 19); return -50; }
            }

            public static int Run(int input)
            {
                _trace = 0;
                var value = input % 2 + 1;
                var index = input % 2 == 0 ? 1 : 5;
                var text = "x" + value;
                var wide = MakeWide(3);
                return (input / 2) switch
                {
                    0 => ArgumentBesideAStruct(text, value, wide),
                    1 => ArgumentAfterStructsByReference(text, value, wide),
                    2 => StructLocalInTheBlock(text, value),
                    3 => StructLocalAcrossTheBlock(text, value, wide),
                    4 => StructsConstructedInTheFilter(text, value, wide),
                    5 => UnboxedInTheFilter(text, value, wide),
                    6 => NumbersInTheFilter(text, value, wide),
                    7 => TwoFilters(text, value, wide),
                    8 => GenericFilter(text, value, wide),
                    9 => GenericFilter(value * 7, value, wide),
                    10 => GenericFilter(MakeNamed(value).Id + 0.5, value, wide),
                    11 => Guarded(() => FilterCallThrows(index)),
                    12 => Guarded(() => FilterItselfThrows(index)),
                    13 => Guarded(() => FilterCatchesItsOwn(index)),
                    14 => Guarded(() => InTheSameMethod(index)),
                    15 => Guarded(() => NestedFilters(index)),
                    16 => Guarded(() => value == 1 ? StaticConstructorUnderAFilter<int>() : StaticConstructorUnderAFilter<string>()),
                    17 => Guarded(() => value == 1 ? DeclinedAfterACollection(text) : RethrownAfterACollection(text)),
                    18 => ReadOnlyFirst(text, new Counted { Count = value == 1 ? int.MaxValue : int.MinValue, Name = text }),
                    19 => ReadOnlyFirst(text, new Long { Number = value == 1 ? long.MaxValue : -1, Name = text }),
                    20 => ReadOnlyFirst(text, new Weighted { Weight = value * -1e300, Name = text, Id = value }),
                    21 => ReadOnlyFirst(text, new Named { Name = value == 1 ? null : text, Id = value }),
                    _ => Guarded(() => ArgumentBesideAStruct(text, value, MakeWide(input)) + FilterCallThrows(index)),
                };
            }
        }
        """;
}
