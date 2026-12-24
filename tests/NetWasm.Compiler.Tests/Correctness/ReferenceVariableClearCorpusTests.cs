// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Reference variables cleared through their address, against desktop .NET: List<string>'s enumerator, whose
// MoveNextRare clears _current with initobj, iterated with allocations and a recursive call between reading the element
// and using it, and modified inside the loop; a generic out parameter cleared with initobj, instantiated over string,
// read after allocations; and the same clear before an await that suspends, read after it resumes. Under GC stress a
// collection before every allocation finds a cleared variable that lost its root.
public sealed class ReferenceVariableClearCorpusTests(CorrectnessTestRunner runner)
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
    public void ReferenceClearsMatchDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new CorpusFixture("ReferenceVariableClears", "NetWasm.Correctness.ReferenceVariableClears", Source, [0, 1, 2, 3])
        {
            CaseId = "references.variable-clears",
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare reference variables cleared through their address with desktop .NET.",
            Optimization = optimization,
        });

    internal const string Source = """
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;
        using System.Threading.Tasks.Sources;

        namespace NetWasm.Correctness.ReferenceVariableClears;

        // A source the program completes.
        public sealed class Source : IValueTaskSource<int>
        {
            private ManualResetValueTaskSourceCore<int> _core;

            public short Version => _core.Version;
            public void Reset() => _core.Reset();
            public void SetResult(int value) => _core.SetResult(value);
            public int GetResult(short token) => _core.GetResult(token);
            public ValueTaskSourceStatus GetStatus(short token) => _core.GetStatus(token);

            public void OnCompleted(Action<object?> continuation, object? state, short token,
                ValueTaskSourceOnCompletedFlags flags) => _core.OnCompleted(continuation, state, token, flags);
        }

        public static class EntryPoint
        {
            private static int _trace = 17;

            private static void Mark(int value) => _trace = unchecked(_trace * 31 + value);

            // Allocates enough that a collection in between moves or frees what lost its root.
            private static int Churn(int seed)
            {
                var total = 0;
                for (var i = 0; i < 4; i++) total += new string((char)('a' + (seed + i) % 26), 3 + i).Length;
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int SumLengths(List<string> items, int depth)
            {
                var total = 0;
                foreach (var item in items)
                {
                    total += Churn(item.Length);
                    if (depth > 0) total += SumLengths(items, depth - 1);
                    total += item.Length * 7 + item[0];
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Modified(List<string> items)
            {
                var total = 0;
                try
                {
                    foreach (var item in items)
                    {
                        total += item.Length;
                        if (total > 9) items.Add("added" + total);
                    }
                }
                catch (InvalidOperationException)
                {
                    total += 1000;
                }
                return total + items.Count;
            }

            private static bool TryGet<T>(T[] items, int index, out T value)
            {
                value = default!;
                if ((uint)index >= (uint)items.Length) return false;
                value = items[index];
                return true;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int OutClears(string[] items, int count)
            {
                var total = 0;
                for (var i = 0; i < count; i++)
                {
                    var found = TryGet(items, i, out var value);
                    total += Churn(i);
                    total += found ? value.Length * 3 + value[value.Length - 1] : (value is null ? -1 : -2);
                }
                return total;
            }

            public static async Task<int> ClearedAcrossAwait(string[] items, Source source, int count)
            {
                var total = 0;
                for (var i = 0; i < count; i++)
                {
                    var found = TryGet(items, i, out var value);
                    total += await new ValueTask<int>(source, source.Version);
                    total += Churn(i);
                    total += found ? value.Length : (value is null ? -1 : -2);
                }
                return total;
            }

            public static int Trace() => _trace;

            public static int Run(int input)
            {
                _trace = 17;
                var items = new List<string>();
                for (var i = 0; i < 6 + input; i++) items.Add(new string((char)('k' + i), 2 + (i + input) % 5));
                Mark(SumLengths(items, 0));
                Mark(SumLengths(items, 2));
                Mark(SumLengths(new List<string>(), 1));
                Mark(Modified(new List<string>(items)));
                Mark(Modified(new List<string> { "a" }));
                var array = items.ToArray();
                Mark(OutClears(array, array.Length + 2));
                Mark(OutClears(Array.Empty<string>(), 2));

                var source = new Source();
                var pending = ClearedAcrossAwait(array, source, array.Length + 1);
                for (var round = 0; round < array.Length + 1; round++)
                {
                    Mark(pending.IsCompleted ? 1 : 0);
                    source.SetResult(round * 5 + input);
                    source.Reset();
                }
                Mark(pending.IsCompleted ? 1 : 0);
                Mark(pending.GetAwaiter().GetResult());
                return _trace;
            }
        }
        """;
}
