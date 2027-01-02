// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

internal sealed class ElseIfChainFinder(
    IConditionalArmsReader arms,
    IRegionTerminalFinder terminals,
    IReservedBlockClassifier reserved,
    IClosedRegionFinder regions) : IElseIfChainFinder
{
    private readonly IConditionalArmsReader _arms = arms ?? throw new ArgumentNullException(nameof(arms));
    private readonly IRegionTerminalFinder _terminals = terminals ?? throw new ArgumentNullException(nameof(terminals));
    private readonly IReservedBlockClassifier _reserved = reserved ?? throw new ArgumentNullException(nameof(reserved));
    private readonly IClosedRegionFinder _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public IReadOnlyList<ElseIfLink> Find(
        ControlFlowStructuringState state,
        BasicBlock block,
        ConditionalArms arms,
        int join,
        ImmutableHashSet<int> allowed)
    {
        var links = new List<ElseIfLink>();
        var bounds = new RegionBounds(join, allowed, _terminals.Find(state));
        while (true)
        {
            ElseIfLink link;
            ConditionalArms next;
            if (StartsLink(arms.WhenTrue) is { } afterTrue && ClosedArm(arms.WhenFalse) is bool falseReaches)
            {
                (link, next) = (new(block, arms.WhenFalse, falseReaches, ContinuesWhenTrue: true, arms.WhenTrue), afterTrue);
            }
            else if (StartsLink(arms.WhenFalse) is { } afterFalse && ClosedArm(arms.WhenTrue) is bool trueReaches)
            {
                (link, next) = (new(block, arms.WhenTrue, trueReaches, ContinuesWhenTrue: false, arms.WhenFalse), afterFalse);
            }
            else
            {
                return links;
            }
            links.Add(link);
            block = state.Graph.GetBlock(link.Continuation);
            arms = next;
        }

        // The arms of a block that would start a further link: a conditional with two targets, entered only from the
        // condition before it, in the allowed blocks, not the join and not reserved.
        ConditionalArms? StartsLink(int start) =>
            start != join &&
            allowed.Contains(start) &&
            state.Graph.SolePredecessor(start) is not null &&
            !_reserved.IsReserved(state, start, bounds.Terminals) &&
            _arms.Read(state.Graph, state.Graph.GetBlock(start)) is { } found && found.WhenTrue != found.WhenFalse
                ? found
                : null;

        // An arm that is a closed region entered only from the condition: whether it reaches the join, or null.
        bool? ClosedArm(int start) =>
            _regions.Find(state, start, new HashSet<int> { block.Index }, bounds)?.ReachesJoin;
    }
}
