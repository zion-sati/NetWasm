// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.TestInfrastructure;

// The containers structured code nests in; the ControlFlow and Wasm tests share it.
public enum StructuredNesting
{
    LabeledBlock,
    LabeledLoop,
    WhenTrue,
    WhenFalse,
    LoopBody,
    LoopContinueBody,
    LoopExitBody,
    PostTestLoopBody,
    PostTestLoopContinueBody,
    PostTestLoopExitBody,
    DispatcherExit,
}

// A structured method whose code nests one kind of container, level after level, around an unreadable sequence that a
// walk throws at (or, for the check that the walk reaches it, an empty one). Its one block ends in a condition that
// branches to itself, so every container's checks pass on the way down.
public static class StructuredNestingFixture
{
    public static readonly StructuredBlockId Block = new(0);

    private static readonly StructuredBlockOccurrence Condition = new(Block, StructuredBlockRole.Owner);

    private static readonly StructuredSequence Empty = new([]);

    // The exception a walk throws at the bottom of the nesting.
    public static Exception ThrowsAtTheBottom(StructuredNesting container, int depth, Action<StructuredMethod> walk) =>
        ThrownByTheBottom(() => walk(Method(container, depth)), () => walk(Method(container, depth, readable: true)));

    // The exception the walk over an unreadable bottom throws. Over the same nesting with an empty bottom the walk must
    // not throw it from the same place (it may throw from a check after the walk, which the fixture need not pass): if
    // it did, the exception would come from a check on the way down, and its frames would not measure the nesting.
    public static Exception ThrownByTheBottom(Action unreadable, Action readable)
    {
        var bottom = Assert.ThrowsAny<Exception>(unreadable);
        var other = Record.Exception(readable);
        Assert.False(
            other is not null && other.GetType() == bottom.GetType() && other.StackTrace == bottom.StackTrace,
            $"The walk throws before it reaches the bottom: {bottom}");
        return bottom;
    }

    public static StructuredMethod Method(StructuredNesting container, int depth, bool readable = false) => new(
        default!,
        Block,
        ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty.Add(
            Block,
            new(
                Block,
                0,
                [],
                [],
                new StructuredConditionalExit(
                    new(0, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null),
                    Block,
                    Block))
            {
                EndOffset = 1,
            }),
        Nest(container, depth, readable),
        [],
        ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
        ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);

    public static StructuredSequence Nest(StructuredNesting container, int depth, bool readable = false)
    {
        var body = readable ? Empty : new StructuredSequence(default);
        for (var level = 0; level < depth; level++)
        {
            body = new StructuredSequence([Wrap(container, body)]);
        }

        return body;
    }

    private static StructuredRegion Wrap(StructuredNesting container, StructuredSequence body) => container switch
    {
        StructuredNesting.LabeledBlock => new StructuredLabeledBlock(Block, body),
        StructuredNesting.LabeledLoop => new StructuredLabeledLoop(Block, body),
        StructuredNesting.WhenTrue => new StructuredIf(Condition, body, Empty),
        StructuredNesting.WhenFalse => new StructuredIf(Condition, Empty, body),
        StructuredNesting.LoopBody => new StructuredLoop(Condition, true, body, Empty, Empty),
        StructuredNesting.LoopContinueBody => new StructuredLoop(Condition, true, Empty, body, Empty),
        StructuredNesting.LoopExitBody => new StructuredLoop(Condition, true, Empty, Empty, body),
        StructuredNesting.PostTestLoopBody => new StructuredPostTestLoop(body, Condition, true, Empty, Empty),
        StructuredNesting.PostTestLoopContinueBody => new StructuredPostTestLoop(Empty, Condition, true, body, Empty),
        StructuredNesting.PostTestLoopExitBody => new StructuredPostTestLoop(Empty, Condition, true, Empty, body),
        StructuredNesting.DispatcherExit => new StructuredDispatcher(null, [], [new(Block, body)]),
        _ => throw new ArgumentOutOfRangeException(nameof(container)),
    };
}
