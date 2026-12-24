// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncResumeEntryEmitterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();
    private readonly FakeDispatch _dispatch = new();
    private readonly RuntimeAsyncLocals _locals = Locals();
    private readonly CilBodyLocal _frame = new(Class("Frame"));
    private readonly CilBodyLabel _start = new();

    private RuntimeAsyncResumeEntryEmitter Emitter() => new(() => _members, _dispatch);

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void BranchesToTheStartOfABodyThatNeverResumes(bool hasSlots, bool hasFrame)
    {
        var slots = hasSlots ? new RuntimeAsyncFrameSlots(Class("Frame"), [], []) : null;

        var elements = Emitter().Emit(_locals, slots, hasFrame ? _frame : null, Resumed(), _start);

        Assert.Equal(["Branch start"], Text(elements, (_start, "start")));
        Assert.Empty(_members.Asked);
    }

    [Fact]
    public void TakesTheFrameOfAResumedActivationAndDispatchesOnItsState()
    {
        var site = Site(1, 0);

        var elements = Emitter().Emit(_locals, new(Class("Frame"), [], []), _frame, Resumed(site), _start);

        Assert.Equal(
        [
            "LoadLocal mode", "LoadInt32 2", "BranchIfNotEqual start", "Call TakeResumingFrame<Sample.Frame>",
            "StoreLocal frame", "LoadLocal frame", "Call State", "StoreLocal state", "Nop",
        ], Text(elements, Names(_locals, (_start, "start"), (_frame, "frame"))));
        Assert.Same(_locals.State, _dispatch.State);
        Assert.Same(_start, _dispatch.Next);
        Assert.Equal([(1, site.Resume)], _dispatch.Targets);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncResumeEntryEmitter(null!, _dispatch));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncResumeEntryEmitter(() => _members, null!));
    }

    private static RuntimeAsyncRoutes Resumed(params RuntimeAsyncSite[] sites) =>
        Routes([.. sites], chains: [.. sites.Select(_ => (IReadOnlyList<int>)[])]);
}
