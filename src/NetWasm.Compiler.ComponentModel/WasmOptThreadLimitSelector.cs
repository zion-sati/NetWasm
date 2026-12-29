// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel;

// wasm-opt holds the whole module, and each of its threads holds more on top, so a large program on a machine with many
// cores can need more memory than there is, and the build then swaps or fails. Fewer threads need less and write the
// same module, only later. A module that fits with every thread gets no limit.
//
// The need is estimated from a 50 MB module, which peaked at about 6 GB with one thread, 9 GB with four and 16 GB with
// sixteen (docs/gaps.md): 100 bytes for each byte of the module and 20 more for each thread, which is above all three.
internal sealed class WasmOptThreadLimitSelector(
    IAvailableMemoryReader memory,
    int processorCount,
    string? configuredThreads) : IWasmOptThreadLimitSelector
{
    public const string ThreadsVariable = "BINARYEN_CORES";

    private const long BytesPerModuleByte = 100;
    private const long BytesPerModuleBytePerThread = 20;

    private readonly IAvailableMemoryReader _memory = memory ?? throw new ArgumentNullException(nameof(memory));
    private readonly int _processorCount = processorCount > 0
        ? processorCount
        : throw new ArgumentOutOfRangeException(nameof(processorCount));

    public int? SelectThreads(long moduleBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(moduleBytes);
        // The user's own choice stands. A module this small fits whatever the machine has.
        if (!string.IsNullOrWhiteSpace(configuredThreads) || moduleBytes < 1024 * 1024 || _processorCount == 1 ||
            _memory.Read() is not { } available)
        {
            return null;
        }
        var forThreads = available - moduleBytes * BytesPerModuleByte;
        var threads = forThreads / (moduleBytes * BytesPerModuleBytePerThread);
        return threads >= _processorCount ? null : (int)Math.Max(1, threads);
    }
}
