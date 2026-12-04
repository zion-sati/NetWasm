// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A try nested in a loop inside a protected region whose finally stays (a foreach over a list at None to O1, an
// interface enumerator or a finally with an effect at every level) falls through to the code after it, a loop that
// leaves the region with a return included (#275). Each shape runs over five payload sets (clean, one that throws,
// one with a value over 100, all three, and one that throws before one that decodes and runs its loop to the end) and
// folds its results, and the finally count, into one value, which must be what desktop .NET computes from Debug and
// Release IL alike. The last set reaches a label both a catch's goto and the loop's normal end go to, whose loop the
// structure once kept only on the catch's path.
public sealed class CatchReturnInForeachCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.Runtime.CompilerServices;

        namespace CatchReturnInForeach;

        public static class EntryPoint
        {
            static int s_finally;

            [MethodImpl(MethodImplOptions.NoInlining)]
            static int[] Decode(byte[] payload) =>
                payload.Length > 100 ? throw new InvalidDataException() : Array.ConvertAll(payload, static b => (int)b);

            static List<byte[]> Payloads(int data) => data switch
            {
                0 => new List<byte[]> { new byte[] { 1, 2 }, new byte[] { 3 } },
                1 => new List<byte[]> { new byte[] { 1 }, new byte[200] },
                2 => new List<byte[]> { new byte[] { 1, 150 } },
                3 => new List<byte[]> { new byte[] { 2 }, new byte[150], new byte[] { 7, 120 } },
                // A payload that decodes after one that did not, whose loop runs to its end, reaching the label the catch
                // goes to by falling into it.
                _ => new List<byte[]> { new byte[150], new byte[] { 1, 2 } },
            };

            // Shape m over each payload set, folded into one value.
            public static int Run(int m)
            {
                var folded = 17;
                for (var data = 0; data < 5; data++)
                {
                    s_finally = 0;
                    var payloads = Payloads(data);
                    var result = m switch
                    {
                        0 => Reported(payloads) ? 1 : 0,
                        1 => NoInnerLoop(payloads) ? 1 : 0,
                        2 => InnerLoopWithoutReturn(payloads),
                        3 => CatchContinues(payloads),
                        4 => CatchLeavesToALaterLabel(payloads),
                        5 => CatchBreaks(payloads),
                        6 => ForWithIncrement(payloads),
                        7 => TwoTries(payloads),
                        8 => TwoLevelsDeep(payloads),
                        9 => OverAnEnumerable(payloads) ? 1 : 0,
                        11 => FinallyLeavesToALaterLabel(payloads),
                        12 => FilterLeavesToALaterLabel(payloads),
                        13 => CatchLeavesToALaterLabelOutsideAnyOtherTry(payloads),
                        _ => ExplicitFinally(payloads.ToArray()) ? 1 : 0,
                    };
                    folded = unchecked(folded * 31 + result * 8 + s_finally);
                }
                return folded & 0x3fffffff;
            }

            // The report: a catch that returns, then a loop that returns, in a foreach over a list.
            static bool Reported(List<byte[]> payloads)
            {
                foreach (var payload in payloads)
                {
                    int[] values;
                    try { values = Decode(payload); }
                    catch (InvalidDataException) { return false; }
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] > 100) return false;
                    }
                }
                return true;
            }

            static bool NoInnerLoop(List<byte[]> payloads)
            {
                foreach (var payload in payloads)
                {
                    int[] values;
                    try { values = Decode(payload); }
                    catch (InvalidDataException) { return false; }
                    if (values.Length > 1 && values[1] > 100) return false;
                }
                return true;
            }

            static int InnerLoopWithoutReturn(List<byte[]> payloads)
            {
                var total = 0;
                foreach (var payload in payloads)
                {
                    int[] values;
                    try { values = Decode(payload); }
                    catch (InvalidDataException) { return -1; }
                    for (var i = 0; i < values.Length; i++) total += values[i];
                }
                return total;
            }

            static int CatchContinues(List<byte[]> payloads)
            {
                var total = 0;
                foreach (var payload in payloads)
                {
                    int[] values;
                    try { values = Decode(payload); }
                    catch (InvalidDataException) { total += 1000; continue; }
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] > 100) return -total - 1;
                        total += values[i];
                    }
                }
                return total;
            }

            static int CatchLeavesToALaterLabel(List<byte[]> payloads)
            {
                var total = 0;
                var errors = 0;
                foreach (var payload in payloads)
                {
                    int[] values;
                    try { values = Decode(payload); }
                    catch (InvalidDataException) { errors++; goto Counted; }
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] > 100) return -total - 1;
                        total += values[i];
                    }
                Counted:
                    for (var j = 0; j < errors; j++)
                    {
                        if (total > 25) return -2;
                        total += 10;
                    }
                }
                return total;
            }

            // The label a protected block's own goto (out through its finally) reaches, as the loop's normal end does.
            static int FinallyLeavesToALaterLabel(List<byte[]> payloads)
            {
                var total = 0;
                var skipped = 0;
                foreach (var payload in payloads)
                {
                    int[] values;
                    try
                    {
                        if (payload.Length > 100)
                        {
                            skipped++;
                            goto Counted;
                        }
                        values = Decode(payload);
                    }
                    finally { s_finally++; }
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] > 100) return -total - 1;
                        total += values[i];
                    }
                Counted:
                    for (var j = 0; j < skipped; j++)
                    {
                        if (total > 25) return -2;
                        total += 10;
                    }
                }
                return total;
            }

            // Filtered catches going to a label a while loop follows.
            static int FilterLeavesToALaterLabel(List<byte[]> payloads)
            {
                var total = 0;
                var errors = 0;
                foreach (var payload in payloads)
                {
                    int[] values;
                    try { values = Decode(payload); }
                    catch (InvalidDataException) when (payload.Length > 160) { errors++; goto Counted; }
                    catch (InvalidDataException) { errors += 2; goto Counted; }
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] > 100) return -total - 1;
                        total += values[i];
                    }
                Counted:
                    while (errors > 0)
                    {
                        if (total > 45) return -2;
                        total += 10;
                        errors--;
                    }
                }
                return total;
            }

            // The catch's group nested in no other try: an indexed loop, which has no enumerator to dispose.
            static int CatchLeavesToALaterLabelOutsideAnyOtherTry(List<byte[]> payloads)
            {
                var total = 0;
                var errors = 0;
                for (var p = 0; p < payloads.Count; p++)
                {
                    int[] values;
                    try { values = Decode(payloads[p]); }
                    catch (InvalidDataException) { errors++; goto Counted; }
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] > 100) return -total - 1;
                        total += values[i];
                    }
                Counted:
                    for (var j = 0; j < errors; j++)
                    {
                        if (total > 25) return -2;
                        total += 10;
                    }
                }
                return total;
            }

            static int CatchBreaks(List<byte[]> payloads)
            {
                var total = 0;
                foreach (var payload in payloads)
                {
                    int[] values;
                    try { values = Decode(payload); }
                    catch (InvalidDataException) { total += 1000; break; }
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] > 100) return -total - 1;
                        total += values[i];
                    }
                }
                return total;
            }

            static int ForWithIncrement(List<byte[]> payloads)
            {
                var total = 0;
                try
                {
                    for (var p = 0; p < payloads.Count; p++)
                    {
                        int[] values;
                        try { values = Decode(payloads[p]); }
                        catch (InvalidDataException) { total += 1000; continue; }
                        for (var i = 0; i < values.Length; i++)
                        {
                            if (values[i] > 100) return -total - 1;
                            total += values[i] * (p + 1);
                        }
                    }
                }
                finally { s_finally++; }
                return total;
            }

            static int TwoTries(List<byte[]> payloads)
            {
                var total = 0;
                foreach (var payload in payloads)
                {
                    int[] values;
                    try { values = Decode(payload); }
                    catch (InvalidDataException) { return -1; }
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] > 100) return -total - 2;
                        total += values[i];
                    }
                    int[] again;
                    try { again = Decode(new byte[values[0] * 60]); }
                    catch (InvalidDataException) { total += 1000; continue; }
                    for (var i = 0; i < again.Length; i++)
                    {
                        if (again[i] > 2) return -total - 3;
                        total += 10;
                    }
                }
                return total;
            }

            static int TwoLevelsDeep(List<byte[]> payloads)
            {
                var total = 0;
                foreach (var payload in payloads)
                {
                    try
                    {
                        int[] values;
                        try { values = Decode(payload); }
                        catch (InvalidDataException) { return -1; }
                        for (var i = 0; i < values.Length; i++)
                        {
                            if (values[i] > 100) return -total - 2;
                            total += values[i];
                        }
                    }
                    finally { s_finally++; }
                }
                return total;
            }

            // An interface enumerator's Dispose stays at every level, so the finally around the loop does too.
            static bool OverAnEnumerable(IEnumerable<byte[]> payloads)
            {
                foreach (var payload in payloads)
                {
                    int[] values;
                    try { values = Decode(payload); }
                    catch (InvalidDataException) { return false; }
                    for (var i = 0; i < values.Length; i++)
                    {
                        if (values[i] > 100) return false;
                    }
                }
                return true;
            }

            // A finally with an effect stays at every level.
            static bool ExplicitFinally(byte[][] payloads)
            {
                try
                {
                    foreach (var payload in payloads)
                    {
                        int[] values;
                        try { values = Decode(payload); }
                        catch (InvalidDataException) { return false; }
                        for (var i = 0; i < values.Length; i++)
                        {
                            if (values[i] > 100) return false;
                        }
                    }
                    return true;
                }
                finally { s_finally++; }
            }
        }
        """;

    public static TheoryData<FinalWasmOptimization, WasmTarget, bool> Cases()
    {
        var cases = new TheoryData<FinalWasmOptimization, WasmTarget, bool>();
        foreach (var level in new[]
                 {
                     FinalWasmOptimization.None, FinalWasmOptimization.O0, FinalWasmOptimization.O1,
                     FinalWasmOptimization.O3, FinalWasmOptimization.Os, FinalWasmOptimization.Oz,
                 })
        {
            cases.Add(level, WasmTarget.Wasm32, true);
            cases.Add(level, WasmTarget.Wasm32, false);
        }
        foreach (var level in new[] { FinalWasmOptimization.O0, FinalWasmOptimization.Oz })
        {
            cases.Add(level, WasmTarget.Wasm64, true);
            cases.Add(level, WasmTarget.Wasm64, false);
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EveryShapeComputesWhatDesktopComputes(FinalWasmOptimization optimization, WasmTarget target, bool optimizedIl)
    {
        using var assets = TestAssets.Create();
        var assembly = optimizedIl
            ? assets.CompileOptimizedSource("CatchReturnInForeach", Source)
            : assets.CompileSource("CatchReturnInForeach", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "CatchReturnInForeach.EntryPoint", "Run", [], Target: target,
            Optimization: optimization));

        var wrong = Expected.Where(pair => pair.Expected != CompilerTestSupport.ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, pair.Shape, target, result.StaticDataEnd)).Select(pair => pair.Shape);
        Assert.Equal("", string.Join(",", wrong));
    }

    // What desktop .NET returns for each shape, from Debug and Release IL.
    private static readonly ImmutableArray<(int Shape, int Expected)> Expected =
    [
        (0, 494083735),
        (1, 494083735),
        (2, 531946879),
        (3, 769333071),
        (4, 533626031),
        (5, 769832023),
        (6, 792448432),
        (7, 540671663),
        (8, 532670575),
        (9, 494083735),
        (10, 495038040),
        (11, 535533711),
        (12, 533623551),
        (13, 533626031),
    ];
}
