// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Objects that no call is left to inline for once a query's own ones are gone, against desktop .NET: the one that holds the
// conditions of two filters in a row, and an enumerator that is either a shared one for an empty source or a new one. The
// filters throw, change their source, log their order and make objects of their own.
public sealed class LeftoverObjectCorpusTests(CorrectnessTestRunner runner)
{
    // As the SDK sets it.
    private static readonly ImmutableDictionary<string, bool> Switches =
        ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false);

    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ObjectsLeftOverMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("LeftoverObjects", "NetWasm.Correctness.LeftoverObjects", Source, [.. Enumerable.Range(0, 24)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            FeatureSwitches = Switches,
        });

    // Two filters in a row call no delegate, and a loop over the enumerator makes none.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ObjectsLeftOverGo(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("LeftoverObjects", Source);
        var options = CompilerTestSupport.CreateReactorOptions(assets, assembly, "NetWasm.Correctness.LeftoverObjects.EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            FeatureSwitches = Switches,
        };

        var program = NetWasmCompiler.Compile(options).Program;

        Assert.False(Uses("Between", static method => method.Definition.Name == "Invoke"));
        Assert.False(Uses("SumOfWalk", static method => method.Definition.Name == ".ctor"));

        bool Uses(string name, Func<MethodInstanceModel, bool> isOne)
        {
            var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values).Where(body => body.Method.Definition.Name == name).ToArray();
            Assert.NotEmpty(bodies);
            return bodies.Any(body => body.Body.Instructions.Any(instruction =>
                instruction.Operand is CilOperand.MethodInstance { Value: var method } && isOne(method)));
        }
    }

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.LeftoverObjects;

        public sealed class RefusedException(string message) : Exception(message);

        // An array's enumerator, as the library writes its own.
        public abstract class Walk : IDisposable
        {
            protected int _index = -1;
            protected readonly int _end;

            protected Walk(int end) => _end = end;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool MoveNext()
            {
                var index = _index + 1;
                if ((uint)index < (uint)_end)
                {
                    _index = index;
                    return true;
                }

                _index = _end;
                return false;
            }

            public void Reset() => _index = -1;

            public void Dispose() { }
        }

        public sealed class ArrayWalk : Walk, IEnumerator<int>
        {
            internal static readonly ArrayWalk Empty = new(null, 0);
            private readonly int[] _array;

            internal ArrayWalk(int[] array, int end) : base(end) => _array = array;

            public int Current
            {
                get
                {
                    if ((uint)_index >= (uint)_end) Refuse(_index);
                    return _array[_index];
                }
            }

            object IEnumerator.Current => Current;

            private static void Refuse(int index) => throw new RefusedException(index < 0 ? "not started" : "ended");
        }

        public static class EntryPoint
        {
            private static string log = "";
            private static IEnumerator<int> kept;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                log = "";
                kept = null;
                var list = new List<int> { 5, 12, 7, 130, 18, 2, 9 };
                string text;
                try
                {
                    text = input switch
                    {
                        0 => $"{Between(list, 5, 100)}",
                        1 => $"{Between([], 5, 100)},{Between([6], 5, 100)},{Between([5], 5, 100)}",
                        2 => $"{Three(list, 3, 100)}",
                        3 => Ordered(list),
                        4 => $"{Refusing(list, 130, -1)}",
                        5 => $"{Refusing(list, -1, 18)}",
                        6 => $"{Changing(list)}",
                        7 => $"{Between(null, 5, 100)}",
                        8 => $"{list.Where(static x => x > 2).Where((Func<int, bool>)null).Count()}",
                        9 => string.Join(",", Mapped(list, 3)),
                        10 => ReadTwice(list, 6),
                        11 => Texts(["b", null, "ab", "", "abc"]),
                        12 => $"{Counting(list)}",
                        13 => $"{ArrayBetween([.. list], 5, 100)},{ArrayBetween([], 5, 100)}",
                        14 => $"{AnyBetween(list, 5, 100)},{AnyBetween(new HashSet<int>(list), 5, 100)},{AnyBetween(list.Select(static x => x + 1), 5, 100)}",
                        15 => $"{SumOfWalk([.. list])},{SumOfWalk([])},{SumOfWalk([4])}",
                        16 => $"{SumOfWalk(null)}",
                        17 => $"{EarlyRead([.. list])}",
                        18 => $"{LateRead([.. list])}",
                        19 => $"{LateRead([])}",
                        20 => $"{Keeping([.. list])},{kept.MoveNext()},{Keeping([])},{kept.MoveNext()}",
                        21 => $"{RefusingWalk([.. list])}",
                        22 => $"{Nested(list, 4)}",
                        _ => $"{Paired(list, [.. list])}",
                    };
                }
                catch (Exception exception)
                {
                    // The harness gives a program no type names.
                    text = exception switch
                    {
                        RefusedException => exception.Message,
                        InvalidOperationException => "changed",
                        ArgumentNullException => "null argument",
                        NullReferenceException => "null reference",
                        _ => "another exception",
                    };
                }

                var hash = 17;
                foreach (var c in text + "|" + log) hash = hash * 31 + c;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Between(List<int> values, int low, int high) => values.Where(x => x > low).Where(x => x < high).Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Three(List<int> values, int low, int high)
            {
                var sum = 0;
                foreach (var x in values.Where(x => x > low).Where(x => x < high).Where(x => (x & 1) != 0)) sum = sum * 3 + x;
                return sum;
            }

            // The second filter runs only for what the first lets through, before the next element's first.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Ordered(List<int> values)
            {
                var calls = 0;
                foreach (var x in values.Where(x => { log += "a" + x; calls++; return x > 6; }).Where(x => { log += "b" + x; calls += 10; return x < 100; })) log += "c" + x;
                return $"{calls}";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Refusing(List<int> values, int first, int second)
            {
                var sum = 0;
                try
                {
                    foreach (var x in values
                        .Where(x => x != first ? x > 6 : throw new RefusedException("first " + sum))
                        .Where(x => x != second ? x < 200 : throw new RefusedException("second " + sum))) sum += x;
                }
                finally
                {
                    log += "sum" + sum;
                }

                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Changing(List<int> values)
            {
                var sum = 0;
                foreach (var x in values.Where(x => { if (x == 130) values.Add(1); return x > 6; }).Where(x => x < 100)) log += sum += x;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static IEnumerable<int> Mapped(List<int> values, int by)
            {
                var result = new List<int>();
                foreach (var x in values.Select(x => x * by).Select(x => x - by)) result.Add(x);
                return result;
            }

            // The query is an object of its own here.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReadTwice(List<int> values, int low)
            {
                var query = values.Where(x => x > low).Where(x => x < 100);
                var first = query.Sum();
                low = 10;
                values.Add(50);
                return $"{first},{query.Sum()},{query.Count()}";
            }

            // The filters make objects, so what they share must live.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Texts(List<string> values)
            {
                var prefix = new string('p', 2);
                var text = "";
                foreach (var x in values.Where(x => (prefix + x).Length > 2).Where(x => (x + prefix + new string('q', x.Length)).Length > 4)) text += x + prefix;
                return text;
            }

            // A filter writes what the other reads.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counting(List<int> values)
            {
                var limit = 4;
                var sum = 0;
                foreach (var x in values.Where(x => x > limit).Where(x => (limit += 2) < 100)) sum = sum * 7 + x + limit;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ArrayBetween(int[] values, int low, int high) => values.Where(x => x > low).Where(x => x < high).Count();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AnyBetween(IEnumerable<int> values, int low, int high) => values.Where(x => x > low).Where(x => x < high).Sum();

            private static IEnumerator<int> WalkOf(int[] array) => array.Length == 0 ? ArrayWalk.Empty : new ArrayWalk(array, array.Length);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumOfWalk(int[] array)
            {
                var sum = 0;
                using var walk = WalkOf(array);
                while (walk.MoveNext()) if ((walk.Current & 1) != 0) sum += walk.Current;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EarlyRead(int[] array)
            {
                using var walk = WalkOf(array);
                return walk.Current;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LateRead(int[] array)
            {
                var sum = 0;
                using var walk = WalkOf(array);
                while (walk.MoveNext()) log += sum += walk.Current;
                return sum + walk.Current;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Keeping(int[] array)
            {
                var sum = 0;
                var walk = WalkOf(array);
                while (sum < 20 && walk.MoveNext()) sum += walk.Current;
                kept = walk;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int RefusingWalk(int[] array)
            {
                var sum = 0;
                using var walk = WalkOf(array);
                while (walk.MoveNext()) sum += walk.Current != 18 ? walk.Current : throw new RefusedException("at " + sum);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(List<int> values, int low)
            {
                var sum = 0;
                foreach (var x in values.Where(x => x > low).Where(x => x < 20))
                {
                    foreach (var y in values.Where(y => y > x).Where(y => y < 100)) sum = sum * 3 + y;
                }

                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Paired(List<int> values, int[] array)
            {
                var sum = 0;
                using var walk = WalkOf(array);
                foreach (var x in values.Where(x => x > 5).Where(x => x < 100)) if (walk.MoveNext()) sum += x * walk.Current;
                return sum;
            }
        }
        """;
}
