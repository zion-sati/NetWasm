// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>A machine that is sold with 8 GB has room for one, which says it has a little less, if enough of it is free.</summary>
internal sealed class MemoryRoomChecker(IMachineMemoryReader memory) : IMemoryRoomChecker
{
    private const long Gigabyte = 1024L * 1024 * 1024;
    // Graphics may take half a gigabyte of the 8.
    private const long LeastTotal = 7 * Gigabyte;
    // What one holds of an ordinary program. It ends when less than the rest is free, and the next build would start another.
    private const long Holds = Gigabyte;

    private readonly IMachineMemoryReader _memory = memory ?? throw new ArgumentNullException(nameof(memory));

    public bool Check()
    {
        var memory = _memory.Read();
        return memory.Total >= LeastTotal && memory.Free - Holds >= memory.LeastFree;
    }
}
