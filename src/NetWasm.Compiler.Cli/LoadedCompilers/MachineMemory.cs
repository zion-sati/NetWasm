// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal readonly record struct MachineMemory(long Total, long Free)
{
    // From what .NET knows. A limit set for its heap (DOTNET_GCHeapHardLimit) can be below what the whole machine has in
    // use. Then what is left of the limit is free, as long as .NET doesn't call the machine's load high.
    public static MachineMemory Of(long available, long load, long heap, long highLoad) =>
        new(available, load <= available ? available - load : Math.Min(available - heap, highLoad - load));

    // What has to stay free for everything else on the machine.
    public long LeastFree => Math.Max(1024L * 1024 * 1024, Total / 10);
}
