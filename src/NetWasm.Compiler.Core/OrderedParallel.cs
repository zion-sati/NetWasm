// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace NetWasm.Compiler.Core;

/// <summary>
/// Runs independent per-item work (validation, metrics) on all cores while behaving like a
/// loop over the items in order: results keep their positions, and when items fail, the
/// failure of the first failing item is the one thrown.
/// </summary>
public static class OrderedParallel
{
    // Below this many items the work runs in turn.
    private const int SerialThreshold = 64;

    public static void For(int count, Action<int> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        _ = Map(count, index =>
        {
            body(index);
            return true;
        });
    }

    public static TResult[] Map<TResult>(int count, Func<int, TResult> body) => Map(count, body, SerialThreshold);

    // For a few items each worth a thread of its own (a whole-program reduction, not one method's check): from two
    // items on, they run side by side.
    public static TResult[] MapEach<TResult>(int count, Func<int, TResult> body) => Map(count, body, 2);

    private static TResult[] Map<TResult>(int count, Func<int, TResult> body, int serialBelow)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var results = new TResult[count];
        // A host with one core, as a host without threads reports, runs the items in turn too.
        if (count < serialBelow || Environment.ProcessorCount == 1)
        {
            for (var index = 0; index < count; index++) results[index] = body(index);
            return results;
        }
        var failures = new ExceptionDispatchInfo?[count];
        var threads = Math.Min(Environment.ProcessorCount, count);
        // Each thread takes the next block of items, about an eighth of its share: most items are a lookup of a few
        // tens of nanoseconds (a type pair classified before), and taking them one at a time made every thread bump
        // one shared counter, and write next to the others' results, for each.
        var block = Math.Max(1, count / (threads * 8));
        var next = 0;
        // Large-stack threads, one per core: a check recurses as deep as the method it checks nests.
        LargeStackWorkRunnerFactory.Shared.Run(threads, _ =>
        {
            for (var start = Interlocked.Add(ref next, block) - block; start < count;
                 start = Interlocked.Add(ref next, block) - block)
            {
                var end = Math.Min(start + block, count);
                for (var index = start; index < end; index++)
                {
                    try
                    {
                        results[index] = body(index);
                    }
#pragma warning disable CA1031 // Rethrown below, in item order.
                    catch (Exception exception)
#pragma warning restore CA1031
                    {
                        failures[index] = ExceptionDispatchInfo.Capture(exception);
                    }
                }
            }
        });
        foreach (var failure in failures) failure?.Throw();
        return results;
    }
}
