// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// Finds a loop's exits in one backward pass over it.
internal sealed class LoopExitFinder : ILoopExitFinder
{
    public bool[] Find(MethodBranchLayout layout, RoslynLoop loop)
    {
        var instructions = layout.Instructions;
        var targets = layout.Targets;
        var exits = new bool[loop.End - loop.Jump];
        for (var index = loop.End - 1; index > loop.Jump; index--)
        {
            if (layout.Blocks[index] != layout.Blocks[loop.Jump]) continue;
            exits[index - loop.Jump - 1] = instructions[index].Operation switch
            {
                CilOperation.Throw or CilOperation.Return => true,
                CilOperation.Branch => Leaves(targets[index], index),
                CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or CilOperation.BranchIfGreaterThanSigned or
                    CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
                    CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfLessThanSigned or
                    CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualSigned or
                    CilOperation.BranchIfLessThanOrEqualUnsigned or CilOperation.BranchIfTrue or CilOperation.BranchIfFalse =>
                    Leaves(targets[index], index) && Leaves(index + 1, index),
                CilOperation.Leave or CilOperation.EndFinally or CilOperation.EndFilter or CilOperation.Rethrow => false,
                _ => Leaves(index + 1, index),
            };
        }
        return exits;

        // A target outside the loop, or one after the instruction that leaves it.
        bool Leaves(int target, int from) =>
            target <= loop.Jump || target > loop.End || target > from && exits[target - loop.Jump - 1];
    }
}
