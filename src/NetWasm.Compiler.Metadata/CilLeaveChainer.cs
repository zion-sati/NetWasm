// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;

namespace NetWasm.Compiler.Metadata;

internal interface ICilLeaveChainer
{
    // The body with every leave that exits more than one protected block or catch handler, through blocks that every
    // such leave passes towards the same target and that hold no later block after the one it leaves, split into
    // leaves that each exit one, through a leave placed at the end of each block the original passes out of.
    ChainedLeaveBody Chain(
        ImmutableArray<CilInstruction> instructions,
        ImmutableArray<CilExceptionRegion> exceptionRegions);
}

internal sealed record ChainedLeaveBody(
    ImmutableArray<CilInstruction> Instructions,
    ImmutableArray<CilExceptionRegion> ExceptionRegions,
    bool Changed);

// The exception group structurer gives a group's leave whose target lies past the group's continuation boundary a
// continuation running to the method's end. Roslyn leaves a try/catch inside a try/finally straight to the statement
// after the outer finally, past the inner group's boundary, so every such group structured the rest of the method
// again: quadratic in the method's nested blocks, and worse where those continuations hold a shared exit, as a
// runtime-async method's suspension exit is. A leave that exits one block at a time, as a state machine's IL already
// has it, keeps each continuation inside the block around it. Leaving through the chain runs the finally handlers in
// the same order, innermost first, and nothing else reaches the added leaves: no instruction falls through the end of a
// protected block or a handler.
// Cost: the scopes and the try starts sorted once, one sweep over the instructions, and for each leave a walk out
// through the scopes it exits with a binary search per step; the added leaves are shared by every leave that passes the
// same scope towards the same target. The planner finds the leaves to chain; the assembler builds the body.
internal sealed class CilLeaveChainer : ICilLeaveChainer
{
    private readonly ILeaveChainPlanner _planner;
    private readonly IChainedLeaveBodyAssembler _assembler;

    public CilLeaveChainer(ILeaveChainPlanner planner, IChainedLeaveBodyAssembler assembler)
    {
        _planner = planner ?? throw new ArgumentNullException(nameof(planner));
        _assembler = assembler ?? throw new ArgumentNullException(nameof(assembler));
    }

    public ChainedLeaveBody Chain(
        ImmutableArray<CilInstruction> instructions,
        ImmutableArray<CilExceptionRegion> exceptionRegions)
    {
        var plan = _planner.Plan(instructions, exceptionRegions);
        return plan is null
            ? new ChainedLeaveBody(instructions, exceptionRegions, Changed: false)
            : _assembler.Assemble(instructions, exceptionRegions, plan);
    }
}
