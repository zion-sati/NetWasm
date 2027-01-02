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
//
// maximumThreads is the build's own limit (NetWasmMaxCpuCount), which holds for a module of any size. Only a limit that
// short memory sets is reported: the build takes longer for it, and nothing the user chose says why.
internal sealed class WasmOptThreadLimitSelector(
    IAvailableMemoryReader memory,
    int processorCount,
    int? maximumThreads,
    string? configuredThreads,
    IWasmOptThreadLimitReporter reporter) : IWasmOptThreadLimitSelector
{
    public const string ThreadsVariable = "BINARYEN_CORES";

    private const long BytesPerModuleByte = 100;
    private const long BytesPerModuleBytePerThread = 20;

    private readonly IAvailableMemoryReader _memory = memory ?? throw new ArgumentNullException(nameof(memory));
    private readonly int _processorCount = processorCount > 0
        ? processorCount
        : throw new ArgumentOutOfRangeException(nameof(processorCount));

    private readonly int? _maximumThreads = maximumThreads is null or > 0
        ? maximumThreads
        : throw new ArgumentOutOfRangeException(nameof(maximumThreads));
    private readonly IWasmOptThreadLimitReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));

    public int? SelectThreads(long moduleBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(moduleBytes);
        // The user's own choice stands.
        if (!string.IsNullOrWhiteSpace(configuredThreads))
        {
            return null;
        }
        var most = Math.Min(_processorCount, _maximumThreads ?? _processorCount);
        int? unlessShort = most < _processorCount ? most : null;
        // A module this small fits whatever the machine has.
        if (moduleBytes < 1024 * 1024 || most == 1 || _memory.Read() is not { } available)
        {
            return unlessShort;
        }
        var forThreads = available - moduleBytes * BytesPerModuleByte;
        var threads = forThreads / (moduleBytes * BytesPerModuleBytePerThread);
        if (threads >= most)
        {
            return unlessShort;
        }
        var limit = (int)Math.Max(1, threads);
        _reporter.Report(limit, most);
        return limit;
    }
}
