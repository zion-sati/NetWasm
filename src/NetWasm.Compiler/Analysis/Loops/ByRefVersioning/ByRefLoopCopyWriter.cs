// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal sealed class ByRefLoopCopyWriter(IVectorLoopMethodResolver methods) : IByRefLoopCopyWriter
{
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public void Write(
        List<CilInstruction> list,
        CilMethodBody body,
        ByRefCandidate candidate,
        int copyCounter,
        HashSet<int> live,
        Dictionary<int, int> indices)
    {
        var (head, condition, back, loopCondition, _, reads, inners) = candidate;
        var counter = loopCondition.Counter;
        var instructions = body.Instructions;
        void Add(CilOperation operation, CilOperand operand) => list.Add(ByRefInstructions.Instruction(operation, operand));

        // The copy, each read marked; branches within the loop go to the copy, others where they went, through a way out
        // that hands the counter back where the exit reads it.
        var marked = reads.Concat(inners.SelectMany(static inner => inner.Reads)).Select(static read => read.Add).ToHashSet();
        var positions = new Dictionary<int, int>();
        var copyStart = list.Count + 1;
        var position = copyStart;
        for (var index = head; index <= back; index++)
        {
            positions[index] = position;
            position += marked.Contains(index) ? 2 : 1;
        }
        var past = back + 1;
        position += live.Contains(past) ? 3 : 1;
        var ways = new Dictionary<int, int>();
        for (var index = head; index <= back; index++)
        {
            if (instructions[index].Operand is CilOperand.BranchTarget { Offset: var target } &&
                indices[target] is var exit && (exit < head || exit > back) && live.Contains(exit) && ways.TryAdd(exit, position))
            {
                position += 3;
            }
        }
        void HandBack()
        {
            Add(CilOperation.LoadLocal, new CilOperand.Index(copyCounter));
            Add(CilOperation.StoreLocal, new CilOperand.Index(counter));
        }
        Add(CilOperation.Branch, RenumberedInstructions.Local(positions[condition]));
        for (var index = head; index <= back; index++)
        {
            var instruction = instructions[index];
            var operand = instruction.Operand switch
            {
                CilOperand.BranchTarget { Offset: var target } when indices[target] is var destination && destination >= head && destination <= back =>
                    RenumberedInstructions.Local(positions[destination]),
                CilOperand.BranchTarget { Offset: var target } when ways.TryGetValue(indices[target], out var way) =>
                    RenumberedInstructions.Local(way),
                CilOperand.Index { Value: var local } when local == counter &&
                    instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal => new CilOperand.Index(copyCounter),
                var unchanged => unchanged,
            };
            // Each copied instruction reports its own line, where the copy, spliced in for the loop's entry branch, would
            // report the branch's: a frame in the copy (a call that throws) reads as O0's.
            list.Add(new CilInstruction(0, 1, instruction.Operation, operand)
            {
                SequencePointOffset = instruction.LineOffset,
                CallSite = instruction.CallSite,
                InlinedFrom = instruction.InlinedFrom,
                Suspends = instruction.Suspends,
            });
            if (marked.Contains(index))
            {
                var element = ByRefInstructions.Method(instruction).MethodArguments[0];
                Add(CilOperation.Call, new CilOperand.MethodInstance(_methods.Resolve(VectorLoopMethod.NonZeroAddress, element)));
            }
        }
        if (live.Contains(past)) HandBack();
        Add(CilOperation.Branch, new CilOperand.BranchTarget(instructions[back].NextOffset));
        foreach (var (exit, _) in ways.OrderBy(static way => way.Value))
        {
            HandBack();
            Add(CilOperation.Branch, new CilOperand.BranchTarget(instructions[exit].Offset));
        }
    }
}
