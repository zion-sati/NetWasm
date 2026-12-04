// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface ISwitchDecidedBranchPruner
{
    // The body to read for what it does under the project's feature switches; never one to emit.
    CilMethodBody Prune(CilMethodBody body);
}

// A body read past the branches its folded feature switches decide, for rules that recognize a callee by its shape
// (an SR member returning its key or its text, SR.Format forwarding to string.Format unless keys are used). A static,
// parameterless Boolean call whose value the switches select, followed past nops by a branch on that value, either
// jumps forward, dropping every instruction from the call to the target, or falls through, dropping the call and the
// branch. A range goes only where no branch from outside it lands in it, and a body with exception regions is read as
// it is. The instructions left keep their offsets, so their branches still name their targets.
internal sealed class SwitchDecidedBranchPruner(
    ICalledMethodResolver calledMethods,
    IFeatureSwitchValueSelector values) : ISwitchDecidedBranchPruner
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IFeatureSwitchValueSelector _values = values ?? throw new ArgumentNullException(nameof(values));

    public CilMethodBody Prune(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (!body.ExceptionRegions.IsEmpty)
        {
            return body;
        }

        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++)
        {
            indices[instructions[index].Offset] = index;
        }
        // The branches that land on each instruction, by the index of the branch.
        var landings = new Dictionary<int, List<int>>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operand is CilOperand.BranchTarget { Offset: var target } && indices.TryGetValue(target, out var landing))
            {
                if (!landings.TryGetValue(landing, out var branches))
                {
                    landings[landing] = branches = [];
                }
                branches.Add(index);
            }
        }

        var kept = ImmutableArray.CreateBuilder<CilInstruction>(instructions.Length);
        var position = 0;
        while (position < instructions.Length)
        {
            if (Decide(instructions, indices, position) is { } end && !LandedFromOutside(landings, position, end))
            {
                position = end;
                continue;
            }
            kept.Add(instructions[position]);
            position++;
        }
        return kept.Count == instructions.Length ? body : body with { Instructions = kept.ToImmutable() };
    }

    // Where the code from the call at the index goes on, when the switches decide the branch after it: the target of a
    // taken branch, or the instruction after one that falls through.
    private int? Decide(ImmutableArray<CilInstruction> instructions, Dictionary<int, int> indices, int index)
    {
        if (instructions[index].Operation != CilOperation.Call ||
            _calledMethods.Resolve(instructions[index]) is not { } method ||
            !method.Definition.IsStatic ||
            !method.Definition.Signature.ParameterSignatureTypes.IsEmpty ||
            method.Definition.Signature.ReturnSignatureType.CanonicalName != "primitive:bool" ||
            _values.Select(method.Definition) is not { } value)
        {
            return null;
        }
        var branch = index + 1;
        while (branch < instructions.Length && instructions[branch].Operation == CilOperation.Nop)
        {
            branch++;
        }
        if (branch == instructions.Length ||
            instructions[branch] is not { Operation: CilOperation.BranchIfTrue or CilOperation.BranchIfFalse, Operand: CilOperand.BranchTarget { Offset: var target } } ||
            !indices.TryGetValue(target, out var targetIndex) ||
            targetIndex <= branch)
        {
            return null;
        }
        return value == (instructions[branch].Operation == CilOperation.BranchIfTrue) ? targetIndex : branch + 1;
    }

    // Whether a branch outside [start, end) lands on an instruction in it.
    private static bool LandedFromOutside(Dictionary<int, List<int>> landings, int start, int end)
    {
        for (var index = start; index < end; index++)
        {
            if (landings.TryGetValue(index, out var branches))
            {
                foreach (var branch in branches)
                {
                    if (branch < start || branch >= end)
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }
}
