// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal sealed class ContinuationBuilder(
    IBlockRangeStructurer ranges,
    ILoopContinuationBuilder loopContinuations,
    IReturnContinuationClassifier returnContinuations) : IContinuationBuilder
{
    private readonly IBlockRangeStructurer _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));
    private readonly ILoopContinuationBuilder _loopContinuations = loopContinuations ?? throw new ArgumentNullException(nameof(loopContinuations));
    private readonly IReturnContinuationClassifier _returnContinuations = returnContinuations ?? throw new ArgumentNullException(nameof(returnContinuations));

    public ImmutableArray<StructuredExceptionContinuationDraft> Build(
        ControlFlowStructuringState state,
        ExceptionGroupSource group,
        ContinuationTarget[] targets) =>
        [.. targets.Select(target => new StructuredExceptionContinuationDraft(target.Offset, Body(state, group, target)))];

    private StructuredSequenceDraft Body(ControlFlowStructuringState state, ExceptionGroupSource group, ContinuationTarget target)
    {
        if (target.End is not int end)
        {
            return StructuredSequenceDraft.Empty;
        }
        // Its code may begin before its target, after the group's handlers: a bottom-tested loop the target is
        // the condition of has its body there.
        var start = Math.Min(target.Offset, group.Extent);
        // A continuation's code is a copy of code the protected block's own flow may also reach (a catch's goto
        // to a label the loop around it falls into): what it emits at a loop's protected boundary must not clip
        // that code out of the enclosing loop, which then reaches it as a copy of its own.
        using var claims = state.BoundaryClaimedBlockBodies.Scope();
        if (target.Loop is { } loop)
        {
            return _loopContinuations.Build(state, target.Offset, start, end, loop, target.Join);
        }
        var body = _ranges.Structure(state, target.Offset, start, end, target.Join);
        if (_returnContinuations.Classify(body))
        {
            state.ContinuationOwnedBlocks.UnionWith(body.Regions.Cast<StructuredBlockDraft>().Select(block => block.Block.Index));
        }
        return body;
    }
}
