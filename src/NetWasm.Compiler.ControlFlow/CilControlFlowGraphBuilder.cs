// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Blocks;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

// Splits a body into basic blocks and connects them. Offsets are bounded by the body's
// size, so leaders, boundaries and blocks by offset are indexed directly; the work is
// linear in the body and its exception regions.
internal sealed class CilControlFlowGraphBuilder : IControlFlowGraphBuilder
{
    private readonly ICilExceptionRegionValidator _exceptionRegions;
    private readonly IBlockLeaderFinder _leaders;
    private readonly IBasicBlockCutter _cutter;
    private readonly IBlockSuccessorFinder _successors;
    private readonly IExceptionalSuccessorFinder _exceptionalSuccessors;
    private readonly IReachableBlockFinder _reachable;

    public CilControlFlowGraphBuilder(ICilExceptionRegionValidator exceptionRegions, IBlockLeaderFinder leaders,
        IBasicBlockCutter cutter, IBlockSuccessorFinder successors, IExceptionalSuccessorFinder exceptionalSuccessors,
        IReachableBlockFinder reachable)
    {
        _exceptionRegions = exceptionRegions ?? throw new ArgumentNullException(nameof(exceptionRegions));
        _leaders = leaders ?? throw new ArgumentNullException(nameof(leaders));
        _cutter = cutter ?? throw new ArgumentNullException(nameof(cutter));
        _successors = successors ?? throw new ArgumentNullException(nameof(successors));
        _exceptionalSuccessors = exceptionalSuccessors ?? throw new ArgumentNullException(nameof(exceptionalSuccessors));
        _reachable = reachable ?? throw new ArgumentNullException(nameof(reachable));
    }

    public ControlFlowGraph Build(CilMethodBody methodBody)
    {
        ArgumentNullException.ThrowIfNull(methodBody);
        var instructions = methodBody.Instructions;
        if (instructions.IsEmpty)
        {
            throw InvalidMethodBody.At(methodBody, 0, "method body is empty");
        }

        var endOffset = instructions[^1].NextOffset;
        _exceptionRegions.Validate(methodBody, endOffset);
        var blocks = _cutter.Cut(instructions, _leaders.Find(methodBody, endOffset));
        var successors = _successors.Find(methodBody, blocks);
        var exceptionalSuccessors = _exceptionalSuccessors.Find(methodBody, blocks);
        return new ControlFlowGraph(
            methodBody,
            blocks.Blocks,
            BlockEdgeDictionary.Over(successors),
            BlockEdgeDictionary.Over(BlockEdgeInversion.Invert(successors)),
            BlockEdgeDictionary.Over(exceptionalSuccessors),
            BlockEdgeDictionary.Over(BlockEdgeInversion.Invert(exceptionalSuccessors)),
            _reachable.Find(methodBody, blocks, successors));
    }
}
