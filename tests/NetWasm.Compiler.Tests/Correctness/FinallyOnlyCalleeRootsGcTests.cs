// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Each case holds a fresh object across a call whose only collection is in a finally that a leave enters: the callee's
// try holds nothing that may raise, so no exception enters the finally, and the callee returns after it. The caller
// continues after that collection, so it must have published what it holds. With a collection before every allocation,
// and garbage that reuses freed memory after it, an object collected too early reads back wrong.
public sealed class FinallyOnlyCalleeRootsGcTests(CorrectnessTestRunner runner)
{
    public static TheoryData<string> Cases() =>
        ["AllocatesInFinally", "CallsAllocatorInFinally", "ReturnsThroughFinally", "AllocatesInOuterFinally"];

    [Theory]
    [MemberData(nameof(Cases))]
    public void WhatTheCallerHoldsSurvivesTheFinallysAllocation(string name) =>
        runner.Run(new("FinallyOnlyCallee" + name, "FinallyOnlyCallee", Source.Replace("CASE", name, StringComparison.Ordinal), [41])
        {
            ExpectedReturnValue = 42,
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection,
            CollectsAtEveryAllocation = true,
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, Backend: CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace FinallyOnlyCallee;

        public sealed class Holder
        {
            public int Value;

            public Holder(int value) => Value = value;
        }

        public static class EntryPoint
        {
            private static Holder? s_sink;

            // Garbage that reuses what a collection freed.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Churn()
            {
                for (var index = 0; index < 64; index++) s_sink = new Holder(-1 - index);
            }

            // Allocates nothing; the holder escapes into it, so no optimization removes its allocation.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Escape(Holder holder)
            {
                if (holder.Value < 0) s_sink = holder;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AllocatingFinally(int count)
            {
                try
                {
                    count++;
                }
                finally
                {
                    s_sink = new Holder(-100);
                }
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CallingFinally(int count)
            {
                try
                {
                    count++;
                }
                finally
                {
                    Churn();
                }
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReturningThroughFinally(int count)
            {
                try
                {
                    return count + 1;
                }
                finally
                {
                    s_sink = new Holder(-100);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OuterFinally(int count)
            {
                try
                {
                    try
                    {
                        count++;
                    }
                    finally
                    {
                        count *= 1;
                    }
                }
                finally
                {
                    s_sink = new Holder(-100);
                }
                return count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AllocatesInFinally(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var counted = AllocatingFinally(0);
                Churn();
                return counted == 1 ? keep.Value : -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CallsAllocatorInFinally(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var counted = CallingFinally(0);
                Churn();
                return counted == 1 ? keep.Value : -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReturnsThroughFinally(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var counted = ReturningThroughFinally(0);
                Churn();
                return counted == 1 ? keep.Value : -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AllocatesInOuterFinally(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var counted = OuterFinally(0);
                Churn();
                return counted == 1 ? keep.Value : -1;
            }

            public static int Run(int input) => CASE(input) == input ? input + 1 : 0;
        }
        """;
}
