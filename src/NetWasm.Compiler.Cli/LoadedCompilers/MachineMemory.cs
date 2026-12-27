// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal readonly record struct MachineMemory(long Total, long Free)
{
    // What has to stay free for everything else on the machine.
    public long LeastFree => Math.Max(1024L * 1024 * 1024, Total / 10);
}
