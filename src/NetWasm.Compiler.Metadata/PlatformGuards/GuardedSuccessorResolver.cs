// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection.Emit;

namespace NetWasm.Compiler.Metadata.PlatformGuards;

internal sealed class GuardedSuccessorResolver : IGuardedSuccessorResolver
{
    // Where a live instruction goes: a proven branch its proven way, any other its targets and its next instruction.
    public ImmutableArray<int> Resolve(ImmutableArray<RawCilInstruction> raw, int index,
        IReadOnlyDictionary<int, int> branches)
    {
        var instruction = raw[index];
        if (branches.TryGetValue(instruction.Offset, out var selected)) return [selected];
        return instruction.OpCode.FlowControl is not (FlowControl.Branch or FlowControl.Return or FlowControl.Throw) &&
            index + 1 < raw.Length
                ? [.. instruction.BranchTargets, raw[index + 1].Offset]
                : instruction.BranchTargets;
    }
}
