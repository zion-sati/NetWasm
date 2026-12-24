// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DeadValues;

internal interface IDeadValueEliminator
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// Values nothing later code can see goes on to read are not computed, as LLVM's dead code elimination drops them: the
// marker (ILiveInstructionMarker) says which instructions stay, and each live one whose value only removed ones would
// have read is followed by a pop. A branch to a removed instruction lands on the next one that stays. Bodies with
// protected regions stay whole, as the liveness the marker reads does not follow them, and so do bodies that already
// carry a proof, which names instructions by offset.
internal sealed class DeadValueEliminator(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackValueOriginAnalysis origins,
    ILiveInstructionMarker marker,
    bool enabled) : IDeadValueEliminator
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly ILiveInstructionMarker _marker = marker ?? throw new ArgumentNullException(nameof(marker));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !body.ExceptionRegions.IsEmpty || body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null ||
            body.ArrayStoreProof is not null)
        {
            return body;
        }
        var validated = _stacks.Validate(_graphs.Build(body));
        if (_marker.Mark(validated, _origins.Analyze(validated)) is not { } marked) return body;
        var instructions = body.Instructions;
        var pop = new CilInstruction(0, 1, CilOperation.Pop, new CilOperand.None());
        var replacements = new List<CilInstruction>[instructions.Length];
        for (var index = 0; index < instructions.Length; index++)
        {
            replacements[index] = !marked.Live[index] ? [] : marked.PopAfter[index] ? [instructions[index], pop] : [instructions[index]];
        }
        return RenumberedInstructions.Splice(body, replacements);
    }
}
