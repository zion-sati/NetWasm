// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// Either nested, each later condition in the arm of the one before that continues the chain, or flat: a labeled block
// that ends at the join, each link an if whose body branches out of it when it reaches the join, followed by what follows
// the last link. A flat link whose condition is a floating-point ordering comparison that fails where its body runs, a
// body with code of its own, holds what follows it in the chain in its other arm instead, so the comparison is tested
// without a negation (OrderedComparisonArmFinder), in chains short enough to nest. A body that only branches stays flat, a
// br_if: nested, Binaryen merges a chain's comparisons into one test that evaluates them all. Conditions are claimed
// innermost first, as recursing into the arms would claim them.
internal sealed class ElseIfChainAssembler(
    IElseIfChainPolicy elseIfChains,
    IConditionalDraftBuilder conditionals,
    IOrderedComparisonArmFinder orderedArms,
    IOrderedChainNestingPolicy orderedNesting) : IElseIfChainAssembler
{
    private readonly IElseIfChainPolicy _elseIfChains = elseIfChains ??
        throw new ArgumentNullException(nameof(elseIfChains));
    private readonly IConditionalDraftBuilder _conditionals = conditionals ??
        throw new ArgumentNullException(nameof(conditionals));
    private readonly IOrderedComparisonArmFinder _orderedArms = orderedArms ??
        throw new ArgumentNullException(nameof(orderedArms));
    private readonly IOrderedChainNestingPolicy _orderedNesting = orderedNesting ??
        throw new ArgumentNullException(nameof(orderedNesting));

    public StructuredRegionDraft Assemble(
        ControlFlowStructuringState state,
        int join,
        IReadOnlyList<ElseIfLink> links,
        IReadOnlyList<StructuredSequenceDraft> bodies,
        StructuredSequenceDraft remainder) =>
        _elseIfChains.Flattens(links.Count)
            ? Flat(state, join, links, bodies, remainder)
            : Nested(state, links, bodies, remainder);

    private StructuredIfDraft Nested(
        ControlFlowStructuringState state,
        IReadOnlyList<ElseIfLink> links,
        IReadOnlyList<StructuredSequenceDraft> bodies,
        StructuredSequenceDraft remainder)
    {
        var conditional = Conditional(state, links[^1], bodies[^1], new StructuredSequenceDraft(remainder.Regions));
        for (var index = links.Count - 2; index >= 0; index--)
        {
            conditional = Conditional(state, links[index], bodies[index], new StructuredSequenceDraft([conditional]));
        }
        return conditional;
    }

    private StructuredLabeledBlockDraft Flat(
        ControlFlowStructuringState state,
        int join,
        IReadOnlyList<ElseIfLink> links,
        IReadOnlyList<StructuredSequenceDraft> bodies,
        StructuredSequenceDraft remainder)
    {
        var nestsOrdered = _orderedNesting.Nests(links.Count);
        // The sequence from the current link on, last region first.
        var following = new List<StructuredRegionDraft>(remainder.Regions.Reverse());
        for (var index = links.Count - 1; index >= 0; index--)
        {
            var link = links[index];
            var body = link.BodyReachesJoin
                ? new StructuredSequenceDraft([.. bodies[index].Regions, new StructuredLabelBranchDraft(join)])
                : bodies[index];
            var continuation = StructuredSequenceDraft.Empty;
            // The body runs where the comparison fails when the arm the comparison holds on continues the chain.
            if (nestsOrdered && !OnlyBranches(bodies[index]) &&
                _orderedArms.HoldsOnTrueArm(state.Validated, link.Block) is { } holdsOnTrue &&
                holdsOnTrue == link.ContinuesWhenTrue)
            {
                continuation = InOrder(following);
                following.Clear();
            }
            following.Add(Conditional(state, link, body, continuation));
        }
        return new StructuredLabeledBlockDraft(join, InOrder(following));
    }

    private StructuredIfDraft Conditional(
        ControlFlowStructuringState state,
        ElseIfLink link,
        StructuredSequenceDraft body,
        StructuredSequenceDraft continuation) =>
        link.ContinuesWhenTrue
            ? _conditionals.Build(state, link.Block, continuation, body)
            : _conditionals.Build(state, link.Block, body, continuation);

    private static StructuredSequenceDraft InOrder(List<StructuredRegionDraft> following) =>
        new([.. Enumerable.Reverse(following)]);

    // An arm with no code: none, or a lone branch out.
    private static bool OnlyBranches(StructuredSequenceDraft arm) => arm.Regions is [] or
        [StructuredLabelBranchDraft or StructuredLoopBreakDraft or StructuredLoopContinueDraft or StructuredDispatcherContinueDraft];
}
