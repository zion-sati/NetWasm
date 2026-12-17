// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Draft;

// The sequences a draft region holds, in the order its code reads them. A region with none is a leaf. A sequence used as
// a region holds itself, but HasBodies leaves it out: the passes that rebuild a draft leave such a sequence as it is.
internal static class StructuredDraftBodies
{
    public static bool HasBodies(StructuredRegionDraft region) => region is
        StructuredIfDraft or StructuredLoopDraft or StructuredPostTestLoopDraft or StructuredLabeledBlockDraft or
        StructuredLabeledLoopDraft or StructuredDispatcherDraft;

    public static int Count(StructuredRegionDraft region) => region switch
    {
        StructuredIfDraft => 2,
        StructuredLoopDraft or StructuredPostTestLoopDraft => 3,
        StructuredLabeledBlockDraft or StructuredLabeledLoopDraft => 1,
        StructuredDispatcherDraft dispatcher => dispatcher.Exits.Length,
        StructuredSequenceDraft => 1,
        _ => 0,
    };

    public static StructuredSequenceDraft Body(StructuredRegionDraft region, int index) => (region, index) switch
    {
        (StructuredIfDraft conditional, 0) => conditional.WhenTrue,
        (StructuredIfDraft conditional, 1) => conditional.WhenFalse,
        (StructuredLoopDraft loop, 0) => loop.Body,
        (StructuredLoopDraft loop, 1) => loop.ContinueBody,
        (StructuredLoopDraft loop, 2) => loop.ExitBody,
        (StructuredPostTestLoopDraft loop, 0) => loop.Body,
        (StructuredPostTestLoopDraft loop, 1) => loop.ContinueBody,
        (StructuredPostTestLoopDraft loop, 2) => loop.ExitBody,
        (StructuredLabeledBlockDraft labeled, 0) => labeled.Body,
        (StructuredLabeledLoopDraft labeled, 0) => labeled.Body,
        (StructuredDispatcherDraft dispatcher, _) => dispatcher.Exits[index].Body,
        (StructuredSequenceDraft nested, 0) => nested,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    // The region with its bodies replaced, in the order Body reads them.
    public static StructuredRegionDraft With(StructuredRegionDraft region, StructuredSequenceDraft[] bodies) => region switch
    {
        StructuredIfDraft conditional => conditional with { WhenTrue = bodies[0], WhenFalse = bodies[1] },
        StructuredLoopDraft loop => loop with { Body = bodies[0], ContinueBody = bodies[1], ExitBody = bodies[2] },
        StructuredPostTestLoopDraft loop => loop with { Body = bodies[0], ContinueBody = bodies[1], ExitBody = bodies[2] },
        StructuredLabeledBlockDraft labeled => labeled with { Body = bodies[0] },
        StructuredLabeledLoopDraft labeled => labeled with { Body = bodies[0] },
        StructuredDispatcherDraft dispatcher => dispatcher with { Exits = WithBodies(dispatcher.Exits, bodies) },
        StructuredSequenceDraft => bodies[0],
        _ => throw new ArgumentException($"A {region.GetType().Name} holds no sequence.", nameof(region)),
    };

    public static ImmutableArray<StructuredDispatcherExitDraft> WithBodies(
        ImmutableArray<StructuredDispatcherExitDraft> exits,
        StructuredSequenceDraft[] bodies)
    {
        var rebuilt = ImmutableArray.CreateBuilder<StructuredDispatcherExitDraft>(exits.Length);
        for (var index = 0; index < exits.Length; index++)
        {
            rebuilt.Add(exits[index] with { Body = bodies[index] });
        }
        return rebuilt.MoveToImmutable();
    }
}
