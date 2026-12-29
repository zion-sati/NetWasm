// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel;

internal sealed class AvailableMemoryReader : IAvailableMemoryReader
{
    public long? Read()
    {
        // The runtime measures the memory in use as part of a collection, so the last one's figure may predate what
        // the build has done since. The youngest generation's collection takes a fresh one for little.
        GC.Collect(0, GCCollectionMode.Forced, blocking: true);
        var memory = GC.GetGCMemoryInfo(GCKind.Any);
        return memory.TotalAvailableMemoryBytes > 0 && memory.MemoryLoadBytes > 0
            ? Math.Max(0, memory.TotalAvailableMemoryBytes - memory.MemoryLoadBytes)
            : null;
    }
}
