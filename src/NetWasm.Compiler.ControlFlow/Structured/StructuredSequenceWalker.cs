// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structured;

// The walk over a method's structured code: a region's bodies are an if's arms, a loop's body, continue body and exit
// body, a labeled block's or labeled loop's body, and a dispatcher's exits. A sequence used as a region holds itself,
// but only a walk that descends into it reads it. An exception region's code is its group's, which a walk reaches by
// scheduling it.
public abstract class StructuredSequenceWalker<TContext> :
    StructuredTreeWalker<StructuredRegion, StructuredSequence, TContext>
{
    protected sealed override ImmutableArray<StructuredRegion> RegionsOf(StructuredSequence sequence) =>
        sequence.Regions;

    // A dispatcher descends even with no exits, so a walk enters every container; a sequence used as a region is a
    // leaf unless a walk descends into it.
    protected override bool Descends(StructuredRegion region) => region is
        StructuredIf or StructuredLoop or StructuredPostTestLoop or StructuredLabeledBlock or StructuredLabeledLoop or
        StructuredDispatcher;

    protected sealed override int BodyCountOf(StructuredRegion region) => region switch
    {
        StructuredIf => 2,
        StructuredLoop or StructuredPostTestLoop => 3,
        StructuredLabeledBlock or StructuredLabeledLoop => 1,
        StructuredDispatcher dispatcher => dispatcher.Exits.Length,
        StructuredSequence => 1,
        _ => 0,
    };

    protected sealed override StructuredSequence BodyOf(StructuredRegion region, int index) => (region, index) switch
    {
        (StructuredIf conditional, 0) => conditional.WhenTrue,
        (StructuredIf conditional, 1) => conditional.WhenFalse,
        (StructuredLoop loop, 0) => loop.Body,
        (StructuredLoop loop, 1) => loop.ContinueBody,
        (StructuredLoop loop, 2) => loop.ExitBody,
        (StructuredPostTestLoop loop, 0) => loop.Body,
        (StructuredPostTestLoop loop, 1) => loop.ContinueBody,
        (StructuredPostTestLoop loop, 2) => loop.ExitBody,
        (StructuredLabeledBlock labeled, 0) => labeled.Body,
        (StructuredLabeledLoop labeled, 0) => labeled.Body,
        (StructuredDispatcher dispatcher, _) => dispatcher.Exits[index].Body,
        (StructuredSequence nested, 0) => nested,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };
}
