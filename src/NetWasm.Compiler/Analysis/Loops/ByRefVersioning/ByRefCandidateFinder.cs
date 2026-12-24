// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal sealed class ByRefCandidateFinder(
    IByRefLoopConditionReader conditions,
    ILoopVersionFallback fallback,
    IByRefReadFinder reads,
    ICarriedReadCollector carried,
    IByRefLoopEntryFinder entryFinder,
    IAddressTakenVariableFinder addressTaken) : IByRefCandidateFinder
{
    private readonly IByRefLoopConditionReader _conditions = conditions ?? throw new ArgumentNullException(nameof(conditions));
    private readonly ILoopVersionFallback _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
    private readonly IByRefReadFinder _reads = reads ?? throw new ArgumentNullException(nameof(reads));
    private readonly ICarriedReadCollector _carried = carried ?? throw new ArgumentNullException(nameof(carried));
    private readonly IByRefLoopEntryFinder _entryFinder = entryFinder ?? throw new ArgumentNullException(nameof(entryFinder));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public List<ByRefCandidate> Find(CilMethodBody body, Dictionary<int, int> indices, HashSet<int> targets)
    {
        var instructions = body.Instructions;
        var addressed = _addressTaken.Find(instructions);
        // Every branch by its target, so a loop finds the branches into it without scanning the body.
        var branches = Enumerable.Range(0, instructions.Length)
            .Where(index => instructions[index].Operand is CilOperand.BranchTarget)
            .Select(index => (Target: indices[((CilOperand.BranchTarget)instructions[index].Operand).Offset], Source: index))
            .OrderBy(static branch => branch.Target)
            .ToArray();
        var emitted = LoopCopyCost.EmittedBefore(instructions);
        var candidates = new List<ByRefCandidate>();
        for (var back = 2; back < instructions.Length; back++)
        {
            if (instructions[back] is not { Operand: CilOperand.BranchTarget { Offset: var headOffset } } ||
                indices[headOffset] is not (> 0 and var head) || head >= back ||
                instructions[head - 1] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var conditionOffset } } ||
                !indices.TryGetValue(conditionOffset, out var condition) || condition <= head || condition >= back ||
                emitted[back + 1] - emitted[head] > ArrayLoopVersioner.LoopInstructionBudget ||
                _entryFinder.Find(branches, head, condition, back) is not var (entries, nested) ||
                _conditions.Read(new ByRefLoop(body, head, condition, back, targets)) is not { Counter: var counter } loopCondition ||
                body.Locals[counter] is not (CliValueKind.I4 or CliValueKind.NativeInt) ||
                addressed.Contains((false, counter)))
            {
                continue;
            }
            var written = Enumerable.Range(head, back - head)
                .Where(index => instructions[index].Operation is CilOperation.StoreLocal or CilOperation.StoreArgument)
                .Select(index => (Argument: instructions[index].Operation == CilOperation.StoreArgument,
                    Index: ((CilOperand.Index)instructions[index].Operand).Value))
                .ToList();
            // The update the reader found is the counter's only store in the loop.
            if (written.Count(store => store == (false, counter)) != 1 || !Invariant(loopCondition.Bound, written.ToHashSet(), addressed))
            {
                continue;
            }
            var reads = _reads.Find(body, loopCondition, written, addressed, targets, branches);
            List<ByRefInnerReads> inners = [];
            if (nested.Count != 0)
            {
                if (_carried.Collect(instructions, candidates, head, back, loopCondition, nested, written.ToHashSet(), targets) is not { } held ||
                    _fallback.Fallback(body, head - 1, entries).IsEmpty)
                {
                    continue;
                }
                inners = held.SelectMany(static inner => inner.Inners).ToList();
                foreach (var (candidate, _) in held) candidates.Remove(candidate);
            }
            if (reads.Count != 0 || inners.Count != 0) candidates.Add(new(head, condition, back, loopCondition, entries, reads, inners));
        }
        return candidates;
    }

    // Constants, and locals and arguments the loop does not write and nothing takes the address of (a write through a
    // reference to one would move the bound past what the test covered), combined by add, subtract and conversions.
    private static bool Invariant(
        ImmutableArray<CilInstruction> bound, HashSet<(bool Argument, int Index)> written, HashSet<(bool Argument, int Index)> addressed)
    {
        var depth = 0;
        foreach (var instruction in bound)
        {
            switch (instruction.Operation)
            {
                case CilOperation.Nop:
                    break;
                case CilOperation.LoadInt32:
                    depth++;
                    break;
                case CilOperation.LoadLocal or CilOperation.LoadArgument:
                    var variable = ByRefInstructions.Key(instruction)!.Value;
                    if (written.Contains(variable) || addressed.Contains(variable)) return false;
                    depth++;
                    break;
                case CilOperation.Add or CilOperation.Subtract:
                    if (--depth < 1) return false;
                    break;
                case CilOperation.ConvertInt32 or CilOperation.ConvertNativeInt:
                    if (depth < 1) return false;
                    break;
                default:
                    return false;
            }
        }
        return depth == 1;
    }
}
