// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncMarkRewriterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();
    private readonly Skips _skips = new();
    private readonly FakeDispatch _dispatch = new();
    private readonly CilBodyLabel _label = new();

    private RuntimeAsyncMarkRewriter Rewriter() => new(() => _members, _skips, _dispatch);

    [Fact]
    public void KeepsAMarkNothingHappensAt()
    {
        var mark = (CilBodyElement.Mark)CilBodyElements.Mark(_label);

        Assert.Same(mark, Assert.Single(Rewriter().Rewrite(Request(), mark, 0)));
        Assert.Empty(_members.Asked);
    }

    // The block's entry and the body's entry come before the mark, which the loop's dispatch follows.
    [Fact]
    public void EntersAPointAtTheMarkAndDispatchesInsideIt()
    {
        var point = new RuntimeAsyncPoint(0, 3, true, 0);
        var site = Site(1, 1);
        var bodyEntry = new CilBodyLabel();
        var request = Request();
        request = request with
        {
            Dispatch = request.Dispatch with
            {
                Entries = request.Dispatch.Entries with
                {
                    BodyEntry = bodyEntry,
                    LoopAt = new Dictionary<int, RuntimeAsyncPoint> { [0] = point },
                },
                Routes = Routes([site], [point], [[0]], new() { [point] = [(0, 0)] }),
            },
        };

        var elements = Rewriter().Rewrite(request, (CilBodyElement.Mark)CilBodyElements.Mark(_label), 0);

        Assert.Equal(
        [
            "Mark entry", "Nop", "Mark body-entry", "Nop", "Mark label", "LoadLocal state", "BranchIfFalse body", "Nop",
            "Mark body",
        ], Text(elements, Names(request.Locals, (point.Entry, "entry"), (bodyEntry, "body-entry"), (_label, "label"),
            (point.Body, "body"))));
        Assert.Equal([(1, site.Resume)], _dispatch.Targets);
        Assert.Same(point.Body, _dispatch.Next);
    }

    // A loop that is no protected block is entered at its own head.
    [Fact]
    public void SkipsAHandlerAndDropsAnInterruptedCallFirst()
    {
        var loop = new RuntimeAsyncPoint(0, 3, false, 0);
        var skip = new RuntimeAsyncHandlerSkip(CilExceptionRegionKind.Finally, null);
        var request = Request();
        request = request with
        {
            Calls = Calls(clearsDirect: [4]),
            Dispatch = request.Dispatch with
            {
                Skips = new Dictionary<int, RuntimeAsyncHandlerSkip> { [4] = skip },
                Entries = request.Dispatch.Entries with { LoopAt = new Dictionary<int, RuntimeAsyncPoint> { [0] = loop } },
            },
        };

        var elements = Rewriter().Rewrite(request, (CilBodyElement.Mark)CilBodyElements.Mark(_label), 4);

        Assert.Equal(["Mark label", "Call Skip", "Call DropInterrupted"], Text(elements, (_label, "label")));
        Assert.Same(skip, _skips.Skip);
        Assert.Same(request.Locals.Suspending, _skips.Suspending);
    }

    [Fact]
    public void StartsTheNestedRunsOfABlockWithStartsOfTheirOwn()
    {
        var point = new RuntimeAsyncPoint(0, 3, true, 0);
        var site = Site(1, 1);
        var held = new RuntimeAsyncProtectedRun(point, new(), [1]);
        var bare = new RuntimeAsyncProtectedRun(null, new(), [2]);
        var request = Request();
        request = request with
        {
            Dispatch = request.Dispatch with
            {
                Entries = request.Dispatch.Entries with
                {
                    NestedRuns = new Dictionary<int, ImmutableArray<RuntimeAsyncProtectedRun>> { [0] = [held, bare] },
                },
                Routes = Routes([site], [point], [[0]], new() { [point] = [(0, 0)] }),
            },
        };

        var elements = Rewriter().Rewrite(request, (CilBodyElement.Mark)CilBodyElements.Mark(_label), 0);

        Assert.Equal(
        [
            "Mark label", "Mark entry", "Nop", "Mark held", "LoadLocal state", "BranchIfFalse body", "Nop", "Mark body",
            "Nop", "Mark bare",
        ], Text(elements, Names(request.Locals, (_label, "label"), (point.Entry, "entry"), (held.Start, "held"),
            (point.Body, "body"), (bare.Start, "bare"))));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncMarkRewriter(null!, _skips, _dispatch));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncMarkRewriter(() => _members, null!, _dispatch));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncMarkRewriter(() => _members, _skips, null!));
    }

    private sealed class Skips : IRuntimeAsyncHandlerSkipEmitter
    {
        public RuntimeAsyncHandlerSkip? Skip { get; private set; }

        public CilBodyLocal? Suspending { get; private set; }

        public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncHandlerSkip skip, CilBodyLocal suspending)
        {
            (Skip, Suspending) = (skip, suspending);
            return [CilBodyElements.Call(Method("Skip"))];
        }
    }
}
