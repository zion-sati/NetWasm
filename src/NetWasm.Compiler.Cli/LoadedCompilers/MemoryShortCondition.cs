// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class MemoryShortCondition(IMachineMemoryReader memory) : IEndingCondition
{
    private readonly IMachineMemoryReader _memory = memory ?? throw new ArgumentNullException(nameof(memory));

    public string? Reason => "the machine ran short of free memory";

    public bool Holds()
    {
        var memory = _memory.Read();
        return memory.Free < memory.LeastFree;
    }
}
