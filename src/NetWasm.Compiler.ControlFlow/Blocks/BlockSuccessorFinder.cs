// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Blocks;

internal sealed class BlockSuccessorFinder : IBlockSuccessorFinder
{
    public ImmutableArray<int>[] Find(CilMethodBody methodBody, CutBlocks cut)
    {
        var (blocks, blockAtOffset) = cut;
        var successors = new ImmutableArray<int>[blocks.Length];
        foreach (var block in blocks)
        {
            var terminator = block.Terminator;
            successors[block.Index] = terminator.Operation switch
            {
                CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or
                    CilOperation.EndFinally or CilOperation.EndFilter =>
                    [],
                CilOperation.Branch or CilOperation.Leave =>
                    [BranchTargetIndex(terminator, blockAtOffset)],
                CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or
                    CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or
                    CilOperation.BranchIfGreaterThanSigned or
                    CilOperation.BranchIfGreaterThanUnsigned or
                    CilOperation.BranchIfGreaterThanOrEqualSigned or
                    CilOperation.BranchIfGreaterThanOrEqualUnsigned or
                    CilOperation.BranchIfLessThanSigned or
                    CilOperation.BranchIfLessThanUnsigned or
                    CilOperation.BranchIfLessThanOrEqualSigned or
                    CilOperation.BranchIfLessThanOrEqualUnsigned =>
                    Distinct(
                        BranchTargetIndex(terminator, blockAtOffset),
                        FallthroughIndex(methodBody, block, blocks)),
                _ => [FallthroughIndex(methodBody, block, blocks)],
            };
        }
        return successors;
    }

    private static ImmutableArray<int> Distinct(int first, int second) =>
        first == second ? [first] : [first, second];

    private static int BranchTargetIndex(CilInstruction instruction, int[] blockAtOffset) =>
        // Leader validation has already established that every target begins a block.
        blockAtOffset[((CilOperand.BranchTarget)instruction.Operand).Offset];

    private static int FallthroughIndex(
        CilMethodBody methodBody,
        BasicBlock block,
        ImmutableArray<BasicBlock> blocks) =>
        block.Index + 1 < blocks.Length
            ? block.Index + 1
            : throw InvalidMethodBody.At(
                methodBody,
                block.Terminator.Offset,
                "control can fall off the end of the method");
}
