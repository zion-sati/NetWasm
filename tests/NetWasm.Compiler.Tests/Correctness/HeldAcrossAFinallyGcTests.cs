// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Each case holds a fresh object across a finally that collects, and reads it at the target of the leave that ran the
// finally: the object is live in the finally though the finally never reads it, so the collection there must find it.
// The try either holds nothing that may raise, so only the leave enters the finally, or calls something that may. With
// a collection before every allocation, and garbage that reuses freed memory after it, an object collected too early
// reads back wrong.
public sealed class HeldAcrossAFinallyGcTests(CorrectnessTestRunner runner)
{
    public static TheoryData<string> Cases() =>
        ["OnlyTheLeaveEnters", "ACallMayRaiseInto", "AnInnerFinallyCollects", "ReturnedThroughTheFinally"];

    [Theory]
    [MemberData(nameof(Cases))]
    public void WhatTheLeavesTargetReadsSurvivesTheFinallysCollection(string name) =>
        runner.Run(new("HeldAcrossAFinally" + name, "HeldAcrossAFinally", Source.Replace("CASE", name, StringComparison.Ordinal), [41])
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

        namespace HeldAcrossAFinally;

        public sealed class Holder
        {
            public int Value;

            public Holder(int value) => Value = value;
        }

        public static class EntryPoint
        {
            private static Holder? s_sink;
            private static int s_count;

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

            // Allocates nothing, but may raise as far as its caller knows.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Count() => s_count++;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OnlyTheLeaveEnters(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var count = 0;
                try
                {
                    count++;
                }
                finally
                {
                    Churn();
                }
                return count == 1 ? keep.Value : -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ACallMayRaiseInto(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                try
                {
                    Count();
                }
                finally
                {
                    Churn();
                }
                return keep.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AnInnerFinallyCollects(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                var count = 0;
                try
                {
                    try
                    {
                        count++;
                    }
                    finally
                    {
                        Churn();
                    }
                    count++;
                }
                finally
                {
                    count++;
                }
                return count == 3 ? keep.Value : -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReturnedThroughTheFinally(int value)
            {
                var keep = new Holder(value);
                Escape(keep);
                try
                {
                    return keep.Value;
                }
                finally
                {
                    Churn();
                    s_count += keep.Value;
                }
            }

            public static int Run(int input) => CASE(input) == input ? input + 1 : 0;
        }
        """;
}
