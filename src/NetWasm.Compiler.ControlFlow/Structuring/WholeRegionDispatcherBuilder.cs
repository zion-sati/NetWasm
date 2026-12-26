// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal sealed class WholeRegionDispatcherBuilder(ICilConditionalBranchClassifier conditionalBranches) : IWholeRegionDispatcherBuilder
{
    private readonly ICilConditionalBranchClassifier _conditionalBranches = conditionalBranches ?? throw new ArgumentNullException(nameof(conditionalBranches));
    public StructuredDispatcherDraft Build(ControlFlowStructuringState state,
        int? entry,
        ImmutableHashSet<int> component)
    {
        var blocks = component.Order().Select(node =>
        {
            var block = state.Graph.GetBlock(node);
            var successors = state.Graph.Successors[node];
            if (_conditionalBranches.Classify(block.Terminator.Operation))
            {
                var branchSelectsFirst =
                    block.Terminator.Operation != CilOperation.BranchIfFalse;
                var (taken, notTaken) = state.Graph.GetConditionalTargets(node);
                return new StructuredDispatcherBlockDraft(
                    block,
                    branchSelectsFirst ? taken : notTaken,
                    branchSelectsFirst ? notTaken : taken)
                {
                    IsOriginal = state.ClaimedBlockBodies.Add(block.Index),
                };
            }
            return new StructuredDispatcherBlockDraft(
                block,
                successors.Length == 0 ? null : successors[0],
                null)
            {
                IsOriginal = state.ClaimedBlockBodies.Add(block.Index),
            };
        }).ToImmutableArray();
        // An entry that is no block of the dispatcher's, a protected block's try, is the exit it takes first.
        var exits = component
            .SelectMany(node => state.Graph.Successors[node])
            .Concat(entry is int first ? [first] : [])
            .Where(successor => !component.Contains(successor))
            .Distinct()
            .Order()
            .Select(target => new StructuredDispatcherExitDraft(
                target,
                StructuredSequenceDraft.Empty))
            .ToImmutableArray();
        return new StructuredDispatcherDraft(entry, blocks, exits);
    }
}
