// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Blocks;

internal sealed class BlockLeaderFinder : IBlockLeaderFinder
{
    public bool[] Find(CilMethodBody methodBody, int endOffset)
    {
        var instructions = methodBody.Instructions;
        var leaders = new bool[endOffset + 1];
        // A branch target outside the body is never an instruction boundary.
        int? outsideTarget = null;
        AddLeader(instructions[0].Offset);
        foreach (var region in methodBody.ExceptionRegions)
        {
            AddBoundary(region.TryOffset);
            AddBoundary(region.TryOffset + region.TryLength);
            AddBoundary(region.HandlerOffset);
            AddBoundary(region.HandlerOffset + region.HandlerLength);
            if (region.FilterOffset is int filterOffset)
            {
                AddBoundary(filterOffset);
            }
        }
        foreach (var instruction in instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget target)
            {
                AddLeader(target.Offset);
                if (instruction.NextOffset < endOffset)
                {
                    AddLeader(instruction.NextOffset);
                }
            }
            else if (IsTerminal(instruction.Operation) &&
                     instruction.NextOffset < endOffset)
            {
                AddLeader(instruction.NextOffset);
            }
        }

        var boundaries = new bool[endOffset + 1];
        foreach (var instruction in instructions)
        {
            if ((uint)instruction.Offset < (uint)boundaries.Length) boundaries[instruction.Offset] = true;
        }
        // The lowest leader that is not an instruction boundary is reported, as a sorted
        // walk of the leaders would find it.
        if (outsideTarget is < 0)
        {
            throw InvalidMethodBody.At(methodBody, outsideTarget.Value, "branch target is not an instruction boundary");
        }
        for (var offset = 0; offset < endOffset; offset++)
        {
            if (leaders[offset] && !boundaries[offset])
            {
                throw InvalidMethodBody.At(methodBody, offset, "branch target is not an instruction boundary");
            }
        }
        if (outsideTarget is int beyond)
        {
            throw InvalidMethodBody.At(methodBody, beyond, "branch target is not an instruction boundary");
        }

        return leaders;

        void AddLeader(int offset)
        {
            if ((uint)offset < (uint)endOffset)
            {
                leaders[offset] = true;
            }
            else if (outsideTarget is not int known || offset < known)
            {
                outsideTarget = offset;
            }
        }

        void AddBoundary(int offset)
        {
            if (offset < endOffset)
            {
                AddLeader(offset);
            }
        }
    }

    private static bool IsTerminal(CilOperation operation) => operation is
        CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or
        CilOperation.EndFinally or CilOperation.EndFilter;
}
