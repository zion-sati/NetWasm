// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal static class ControlTargets
{
    // Every offset control reaches other than by falling through: branch targets and region entries (switches are
    // lowered when IL is decoded).
    public static HashSet<int> Of(CilMethodBody body)
    {
        var targets = new HashSet<int>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget branch) targets.Add(branch.Offset);
        }

        foreach (var region in body.ExceptionRegions)
        {
            targets.Add(region.TryOffset);
            targets.Add(region.HandlerOffset);
            if (region.FilterOffset is int filter) targets.Add(filter);
        }

        return targets;
    }

    // Whether control goes on to the next instruction after this one.
    public static bool FallsThrough(CilInstruction instruction) =>
        instruction.Operation is not (CilOperation.Branch or CilOperation.Leave or CilOperation.Return or CilOperation.Throw or
            CilOperation.Rethrow or CilOperation.EndFinally or CilOperation.EndFilter);
}
