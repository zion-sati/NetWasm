// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ThreeWayTests;

// A comparison that breaks ties, `c != 0 ? c : d` with c the result of a CompareTo, is a select once d only computes a
// number, as the stable sort of OrderBy compares two positions where the keys are equal. A test of it against a constant
// becomes a test of c where c is not 0, and of d where it is:
//   c; d; c; select; K; b<cc> T      c; brfalse D; c; K; b<cc> T; br past   D: d; K; b<cc> T   past:
// Each test of c is then one of the two values c compared (ThreeWayCompareTestFolder), and d is computed only for a tie.
// A body with protected regions is left alone, as
// that folder leaves it.
internal sealed class TieBreakTestSplitter(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IPureInstructionEffectReader effects,
    IBranchEntryCounter entries,
    IComparisonResultLocalFinder results,
    IMethodRewriteRule cutOff) : IMethodRewriteRule
{
    // The instructions the other value may take to compute.
    internal const int OtherValueInstructionLimit = 8;

    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IPureInstructionEffectReader _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IBranchEntryCounter _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IComparisonResultLocalFinder _results = results ?? throw new ArgumentNullException(nameof(results));
    private readonly IMethodRewriteRule _cutOff = cutOff ?? throw new ArgumentNullException(nameof(cutOff));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // The proofs are keyed by instruction offset, which the rewrite renumbers.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null || !body.ExceptionRegions.IsEmpty ||
            !HoldsATest(body.Instructions))
        {
            return body;
        }
        // Code that inlining cut off, or the nops it left, may stand between the comparison and its store.
        body = _cutOff.Rewrite(body);
        var instructions = body.Instructions;
        var results = _results.Find(instructions);
        if (results.Count == 0) return body;
        var entered = _entries.Count(body);
        var entryStacks = _stacks.Validate(_graphs.Build(body)).InstructionEntryStacks;
        List<CilInstruction>[]? replacements = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (Local(instructions[index]) is not { } local || !results.Contains(local) ||
                SelectAfter(body, entryStacks, index, local) is not { } select ||
                Enumerable.Range(index + 1, select + 2 - index).Any(position => entered.GetValueOrDefault(instructions[position].Offset) != 0))
            {
                continue;
            }
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            var load = instructions[index];
            var test = instructions[select + 2];
            replacements[index] =
            [
                load,
                Branch(load, CilOperation.BranchIfFalse, instructions[index + 1].Offset),
                load,
                load with { Operation = CilOperation.LoadInt32, Operand = instructions[select + 1].Operand },
                load with { Operation = test.Operation, Operand = test.Operand },
                Branch(load, CilOperation.Branch, test.NextOffset),
            ];
            replacements[select - 1] = [];
            replacements[select] = [];
            index = select + 2;
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }

    // The select of the local at index, where it is not 0, and of a number computed in between.
    private int? SelectAfter(CilMethodBody body, StackDictionary entryStacks, int index, int local)
    {
        var instructions = body.Instructions;
        var values = 0;
        for (var position = index + 1; position <= index + OtherValueInstructionLimit + 1; position++)
        {
            var instruction = instructions[position];
            if (values == 1 && Local(instruction) == local && EndsInATest(instructions, position + 1)) return position + 1;
            if (!entryStacks.TryGetValue(instruction.Offset, out var entry) ||
                _effects.Read(body, instruction, entry, divisor: null) is not { } effect || effect.Pops > values)
            {
                return null;
            }
            values += 1 - effect.Pops;
        }
        return null;
    }

    private static bool HoldsATest(ImmutableArray<CilInstruction> instructions)
    {
        for (var index = 0; index < instructions.Length; index++)
        {
            if (EndsInATest(instructions, index)) return true;
        }
        return false;
    }

    // A body ends in no value, so the two instructions after a select exist where the first is a constant.
    private static bool EndsInATest(ImmutableArray<CilInstruction> instructions, int select) =>
        instructions[select].Operation == CilOperation.Select &&
        instructions[select + 1].Operation == CilOperation.LoadInt32 &&
        instructions[select + 2].Operation is >= CilOperation.BranchIfEqual and <= CilOperation.BranchIfLessThanOrEqualUnsigned;

    private static int? Local(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } ? local : null;

    private static CilInstruction Branch(CilInstruction source, CilOperation operation, int offset) =>
        source with { Operation = operation, Operand = new CilOperand.BranchTarget(offset) };
}
