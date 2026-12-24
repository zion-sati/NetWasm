// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal sealed class ChainedInstructionWriter : IChainedInstructionWriter
{
    public ImmutableArray<CilInstruction> Write(ImmutableArray<CilInstruction> instructions, ChainPlan plan, LeavePlacement placement)
    {
        var methodEnd = instructions[^1].NextOffset;
        var result = ImmutableArray.CreateBuilder<CilInstruction>(placement.Length);
        void EmitAdded(int offset)
        {
            if (!placement.AddedAt.TryGetValue(offset, out var keys)) return;
            foreach (var key in keys)
            {
                // The next scope out on the way to the target, or the target itself once the scope around it is reached.
                var next = plan.Scopes.Parents[key.Scope];
                var destination = next >= 0 && !plan.Scopes.Ranges[next].Contains(key.Target) &&
                    placement.AddedIndices.TryGetValue(new ChainStep(next, key.Target), out var hop)
                    ? hop
                    : placement.Starts[key.Target];
                result.Add(new CilInstruction(result.Count, result.Count + 1, CilOperation.Leave,
                    new CilOperand.BranchTarget(destination))
                {
                    OriginalOffset = plan.Hops.Sources[key],
                });
            }
        }
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            EmitAdded(instruction.Offset);
            var operand = plan.Hops.FirstHops.TryGetValue(index, out var firstHop)
                ? new CilOperand.BranchTarget(placement.AddedIndices[firstHop])
                : Rewrite(instruction.Operand, placement.Starts);
            result.Add(instruction with
            {
                Offset = result.Count,
                NextOffset = result.Count + 1,
                Operand = operand,
                OriginalOffset = instruction.SourceOffset,
            });
        }
        EmitAdded(methodEnd);
        return result.MoveToImmutable();
    }

    // Switches are lowered before leaves are chained (CilDecoder), so a branch is the only operand with a target.
    private static CilOperand Rewrite(CilOperand operand, IReadOnlyDictionary<int, int> starts) =>
        operand is CilOperand.BranchTarget target ? new CilOperand.BranchTarget(starts[target.Offset]) : operand;
}
