// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Methods that use one local for several objects in turn, against desktop .NET: loops over queries one after another and
// inside each other, which the C# compiler gives one local for their enumerators, a query read twice, a variable set again
// in a loop, on one path only, and inside a try whose handler, filter or finally reads it.
public sealed class ReusedLocalCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ReusedLocalsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("ReusedLocals", "NetWasm.Correctness.ReusedLocals", Source, [.. Enumerable.Range(0, 42)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            // As the SDK sets it.
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ReusedLocals;

        public sealed class Box(int value)
        {
            public int Value = value;
        }

        public static class EntryPoint
        {
            private static string log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                log = "";
                var limit = input % 3;
                var list = new List<int> { 4, 1, 3, 2 };
                var array = new int[] { 5, 1, 7 };
                try
                {
                    var result = (input / 3) switch
                    {
                        0 => InTurn(list, array),
                        1 => InsideEachOther(list, limit),
                        2 => ReadTwice(list, limit),
                        3 => ThrowsInTheSecond(list, limit),
                        4 => SetAgain(limit),
                        5 => SetOnOnePath(limit),
                        6 => LastOfALoop(limit),
                        7 => ReadByAHandler(limit),
                        8 => ReadByAFinally(limit),
                        9 => ReadByAFilter(limit),
                        10 => OtherKindsInTurn(list, limit),
                        11 => LeavesEarly(list, limit),
                        12 => InALoop(list, limit),
                        _ => ReadTwiceInTurn(list, array),
                    };
                    log += "=" + result;
                }
                catch (InvalidOperationException refused) { log += "!" + refused.Message; }
                var hash = 17;
                foreach (var c in log) hash = hash * 31 + c;
                return hash;
            }

            private static int Note(int value)
            {
                log += value + ",";
                return value;
            }

            private static void Refuse(int value) => throw new InvalidOperationException("no " + value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InTurn(List<int> list, int[] array)
            {
                var sum = 0;
                foreach (var x in list.Where(x => x > 1)) sum = sum * 3 + x;
                foreach (var x in list.Where(x => x < 4)) sum = sum * 5 + x;
                foreach (var x in array.Select(x => x + 1)) sum = sum * 7 + x;
                foreach (var x in list.Where(x => x != 3).Select(x => x * 2)) sum = sum * 11 + x;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InsideEachOther(List<int> list, int limit)
            {
                var sum = 0;
                foreach (var x in list.Where(x => x > limit))
                {
                    foreach (var y in list.Where(y => y < x)) sum = sum * 3 + y;
                    foreach (var y in list.Where(y => y > x)) sum = sum * 5 + y;
                }
                foreach (var x in list.Where(x => x == limit)) sum = sum * 7 + x;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadTwice(List<int> list, int limit)
            {
                var sum = 0;
                var query = list.Where(x => x > limit);
                foreach (var x in query) sum = sum * 3 + x;
                list.Add(9);
                foreach (var x in query) sum = sum * 5 + x;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadTwiceInTurn(List<int> list, int[] array)
            {
                var sum = 0;
                var first = list.Where(x => x > 1);
                foreach (var x in first) sum = sum * 3 + x;
                foreach (var x in first) sum = sum * 5 + x;
                var second = array.Where(x => x > 1);
                foreach (var x in second) sum = sum * 7 + x;
                foreach (var x in second) { foreach (var y in first) sum = sum * 11 + y - x; }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ThrowsInTheSecond(List<int> list, int limit)
            {
                var sum = 0;
                foreach (var x in list.Where(x => Note(x) > limit)) sum = sum * 3 + x;
                try
                {
                    foreach (var x in list.Where(x => { if (x == limit + 1) Refuse(x); return true; })) sum = sum * 5 + Note(x);
                }
                catch (InvalidOperationException refused) { log += refused.Message; }
                foreach (var x in list.Where(x => Note(x) < 3)) sum = sum * 7 + x;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SetAgain(int limit)
            {
                var box = new Box(limit);
                box.Value += 5;
                var sum = box.Value;
                box = new Box(sum * 2);
                sum += box.Value;
                box = new Box(sum * 3) { Value = 4 };
                return sum * 10 + box.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SetOnOnePath(int limit)
            {
                var box = new Box(3);
                var sum = box.Value++;
                if (limit != 1) box = new Box(7);
                sum = sum * 10 + box.Value;
                if (limit == 2) box = null;
                return sum * 10 + (box is null ? 1 : box.Value);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LastOfALoop(int limit)
            {
                Box last = null;
                var sum = 0;
                for (var index = 0; index < limit + 2; index++)
                {
                    if (last != null) sum = sum * 10 + last.Value;
                    last = new Box(index + 1);
                    if (index == 1) last.Value = 8;
                }
                return sum * 10 + last.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadByAHandler(int limit)
            {
                var box = new Box(1);
                try
                {
                    if (limit == 0) Refuse(0);
                    box = new Box(2);
                    if (limit == 1) Refuse(1);
                    box = new Box(3);
                    Refuse(2);
                }
                catch (InvalidOperationException) { return box.Value; }
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadByAFinally(int limit)
            {
                var sum = 0;
                for (var index = 0; index < 3; index++)
                {
                    Box box = null;
                    try
                    {
                        box = new Box(index);
                        if (index == limit) continue;
                        box = new Box(index + 5);
                    }
                    finally { sum = sum * 10 + box.Value; }
                    sum += 1;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadByAFilter(int limit)
            {
                var box = new Box(0);
                try
                {
                    box = new Box(limit);
                    Refuse(box.Value);
                }
                catch (InvalidOperationException) when (box.Value == 1) { box = new Box(20); }
                catch (InvalidOperationException) { box.Value += 30; }
                return box.Value;
            }

            private static IEnumerable<int> Own(int count)
            {
                for (var index = 0; index < count; index++) yield return Note(index);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OtherKindsInTurn(List<int> list, int limit)
            {
                var sum = 0;
                foreach (var x in Own(limit + 1)) sum = sum * 3 + x;
                foreach (var x in list.Where(x => x > limit)) sum = sum * 5 + x;
                IEnumerable<int> either = limit == 0 ? list : limit == 1 ? new HashSet<int> { 6, 7 } : Own(2);
                foreach (var x in either) sum = sum * 7 + x;
                foreach (var x in Own(2)) sum = sum * 11 + x;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LeavesEarly(List<int> list, int limit)
            {
                foreach (var x in list.Where(x => x > 2)) if (Note(x) == limit + 2) return x;
                foreach (var x in list.Where(x => x < 3)) if (Note(x) == limit) break;
                foreach (var x in list.Where(x => x > limit)) if (Note(x) == 1) return 100;
                return 200;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InALoop(List<int> list, int limit)
            {
                var sum = 0;
                for (var index = 0; index <= limit; index++)
                {
                    foreach (var x in list.Where(x => x > index)) sum = sum * 3 + x;
                    foreach (var x in list.Where(x => x <= index)) sum = sum * 5 + x;
                }
                return sum;
            }
        }
        """;
}
