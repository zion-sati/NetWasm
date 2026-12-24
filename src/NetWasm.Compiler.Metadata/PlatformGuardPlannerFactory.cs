// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.PlatformGuards;

namespace NetWasm.Compiler.Metadata;

internal static class PlatformGuardPlannerFactory
{
    public static IPlatformGuardPlanner Create(IRawCilInstructionReader instructions)
    {
        var successors = new GuardedSuccessorResolver();
        return new PlatformGuardPlanner(instructions, new PlatformFalseCallFinder(), new LiveInstructionFinder(successors),
            new LivePredecessorFinder(successors), new GuardBranchProver());
    }
}
