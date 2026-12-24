// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A struct with references, used in a block the program skips, before an allocation. A collection there reads what the struct
// holds, which is nothing: no access may go through an address that only the skipped block computes.
public sealed class SkippedStructCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked")]
    [InlineData(FinalWasmOptimization.Oz, "Release-Wasm32-Direct-Linked")]
    public void ACollectionAfterASkippedStructReadsNoInvalidAddress(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new($"SkippedStruct{optimization}", "NetWasm.Correctness.SkippedStruct", Source, [0, 1, 2, 3, 6])
        {
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection,
            ChecksMemory = true,
            Optimization = optimization,
            ReportAllMismatches = true,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.SkippedStruct;
        public struct Holder { public object A; public string B; public int C; public object D; }
        public static class EntryPoint
        {
            private static int calls;
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static object Make(int n) { calls++; return new int[n & 3]; }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fill(ref Holder h, object o, int n) { h.A = o; h.B = "x" + n; h.C = n; h.D = new int[2]; }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Read(ref Holder h) => h.B.Length + h.C + ((int[])h.D).Length + (h.A == null ? 0 : 1);

            // The arm that needs the frame returns; its struct is used in one block that may not run, and an allocation follows.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Returns(bool framed, bool used, object o, int n)
            {
                if (framed)
                {
                    var r = n;
                    if (used) { var h = default(Holder); Fill(ref h, o, n); r = Read(ref h); }
                    var made = Make(r);
                    return r + ((int[])made).Length + ((int[])Make(n)).Length;
                }
                return n * 3 + calls;
            }

            // The same, where the framed arm throws.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Throws(bool framed, bool used, object o, int n)
            {
                if (framed)
                {
                    var r = n;
                    if (used) { Holder h; h = default; Fill(ref h, o, n); r = Read(ref h); }
                    var made = Make(r);
                    throw new InvalidOperationException("n" + (r + ((int[])made).Length));
                }
                return n * 5;
            }

            // Two structs in blocks that exclude each other.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Two(int kind, object o, int n)
            {
                if (n == 1000) return -1;
                if (kind != 3)
                {
                    var r = 0;
                    if (kind == 0) { var h = default(Holder); Fill(ref h, o, n); r = Read(ref h); }
                    else if (kind == 1) { var g = default(Holder); Fill(ref g, Make(n), n + 1); r = Read(ref g) * 2; }
                    var made = Make(r);
                    return r + ((int[])made).Length;
                }
                return n;
            }

            // An ordinary frame, not placed on a branch.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Plain(bool used, object o, int n)
            {
                var r = n;
                if (used) { var h = default(Holder); Fill(ref h, o, n); r = Read(ref h); }
                var made = Make(r);
                return r + ((int[])made).Length;
            }

            public static int Trace() => calls;

            public static int Run(int input)
            {
                var o = new object(); var used = (input & 1) != 0; var s = 17;
                s = s * 31 + Returns(true, used, o, input); s = s * 31 + Returns(false, used, o, input);
                try { s = s * 31 + Throws(true, used, o, input); } catch (InvalidOperationException e) { s = s * 31 + e.Message.Length; }
                s = s * 31 + Two(input & 3, o, input); s = s * 31 + Two(2, o, input); s = s * 31 + Plain(used, o, input);
                return s * 31 + calls;
            }
        }
        """;
}
