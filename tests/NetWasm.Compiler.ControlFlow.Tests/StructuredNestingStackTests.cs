// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests;

// The passes over a structured draft recurse once per nesting level, and the browser compiler runs them on the
// engine's stack, where a dispatcher nests a level per exit (CoreLib's number formatting nests about a hundred). A
// level costs only the pass's own frames: a query in the recursion cost four more, which ran WebKit out of stack. An
// unreadable sequence at the bottom of the nesting throws there, so the exception's stack trace counts the frames; a
// tiered-up method may inline a level's smaller frame, never add one.
public sealed class StructuredNestingStackTests
{
    private const int Shallow = 10;
    private const int Deep = 110;

    [Fact]
    public void ExceptionRegionOwnershipProjectionCostsAtMostTwoFramesALevel() =>
        Assert.InRange(
            FramesPerLevel(body => new ExceptionRegionOwnershipProjectorDraft(new NoGroups(), new NoParents())
                .Project(Method(body))),
            1,
            2);

    [Fact]
    public void ControlFlowOwnershipProjectionCostsAtMostTwoFramesALevel() =>
        Assert.InRange(
            FramesPerLevel(body => new StructuredControlFlowOwnershipProjector()
                .Project(Method(body), ImmutableDictionary<int, int>.Empty)),
            1,
            2);

    [Fact]
    public void StructuredProjectionCostsAtMostTwoFramesALevel() =>
        Assert.InRange(
            FramesPerLevel(body => new StructuredControlFlowProjector().Project(
                body,
                Method(body),
                ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty,
                ImmutableDictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupId>.Empty,
                null)),
            1,
            2);

    [Fact]
    public void TheDispatcherSearchCostsOneFrameALevel() =>
        Assert.Equal(1, FramesPerLevel(body => StructuredDispatcherDrafts.Contains(body)));

    // The frames a walk adds per level, from where it throws at the bottom of a shallow and of a deep nesting.
    private static double FramesPerLevel(Action<StructuredSequenceDraft> walk) =>
        (double)(FramesAtTheBottom(walk, Deep) - FramesAtTheBottom(walk, Shallow)) / (Deep - Shallow);

    private static int FramesAtTheBottom(Action<StructuredSequenceDraft> walk, int depth)
    {
        // A sequence of default regions cannot be read: the walk throws when it reaches it.
        var body = new StructuredSequenceDraft(default);
        for (var level = 0; level < depth; level++)
        {
            body = new StructuredSequenceDraft([new StructuredLabeledBlockDraft(level, body)]);
        }

        return new StackTrace(Assert.ThrowsAny<Exception>(() => walk(body))).FrameCount;
    }

    private static StructuredMethodDraft Method(StructuredSequenceDraft body) =>
        new(default!, body, [], []);

    private sealed class NoGroups : IExceptionGroupCollector
    {
        public ImmutableArray<StructuredExceptionGroupDraft> Collect(StructuredMethodDraft method) => [];
    }

    private sealed class NoParents : IExceptionGroupParentMapBuilder
    {
        public IReadOnlyDictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?> Build(
            ImmutableArray<StructuredExceptionGroupDraft> exceptionGroups) =>
            new Dictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?>();
    }
}
