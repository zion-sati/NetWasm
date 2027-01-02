// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class MachineMemoryReader : IMachineMemoryReader
{
    public MachineMemory Read()
    {
        // .NET notes the machine's load as it collects.
        GC.Collect(0);
        var memory = GC.GetGCMemoryInfo(GCKind.Any);
        return MachineMemory.Of(memory.TotalAvailableMemoryBytes, memory.MemoryLoadBytes, memory.HeapSizeBytes, memory.HighMemoryLoadThresholdBytes);
    }
}
