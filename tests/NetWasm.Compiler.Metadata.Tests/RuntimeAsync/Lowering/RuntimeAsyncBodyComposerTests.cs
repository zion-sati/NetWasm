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

public sealed class RuntimeAsyncBodyComposerTests
{
    private readonly Parts _parts = new();

    private RuntimeAsyncBodyComposer Composer() => new(_parts, _parts, _parts, _parts, _parts);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PutsThePrologueTheResumeEntryTheBodyAndTheExitsInOrder(bool suspends)
    {
        var frame = new CilBodyLocal(Class("Frame"));
        var request = Request() with { Frame = frame, Frames = new(Class("Frame"), [], []) };
        if (suspends) request = request with { Split = request.Split with { Suspending = [Site(1, 0)] } };

        var composed = Composer().Compose(request);

        Assert.Equal(["Call Prologue", "Call Entry", "Call Body", "Call Exits"], Text(composed.Elements));
        Assert.Same(_parts.Result, composed.Guard);
        Assert.Same(frame, composed.Frame);
        Assert.Equal([!suspends, !suspends], _parts.NeverSuspends);
        Assert.Same(request.Exits.TryStart, _parts.TryStart);
        Assert.Same(request.Dispatch.Entries.Start, _parts.Start);
        Assert.Same(request.Dispatch.Routes, _parts.Routes);
        Assert.Same(request.Frames, _parts.Frames);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyComposer(null!, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyComposer(_parts, null!, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyComposer(_parts, _parts, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyComposer(_parts, _parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyComposer(_parts, _parts, _parts, _parts, null!));
    }

    private sealed class Parts : IRuntimeAsyncGuardBuilder, IRuntimeAsyncPrologueEmitter, IRuntimeAsyncResumeEntryEmitter,
        IRuntimeAsyncBodyRewriter, IRuntimeAsyncExitEmitter
    {
        public RuntimeAsyncGuard Result { get; } = new([], [], [], null, false);

        public List<bool> NeverSuspends { get; } = [];

        public CilBodyLabel? TryStart { get; private set; }

        public CilBodyLabel? Start { get; private set; }

        public RuntimeAsyncRoutes? Routes { get; private set; }

        public RuntimeAsyncFrameSlots? Frames { get; private set; }

        public RuntimeAsyncGuard Build(RuntimeAsyncMethod method, RuntimeAsyncLocals locals, RuntimeAsyncExits exits,
            bool neverSuspends)
        {
            NeverSuspends.Add(neverSuspends);
            return Result;
        }

        public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncLocals locals, CilBodyLocal? frame,
            ImmutableArray<CilBodyElement> takesMode, CilBodyLabel tryStart)
        {
            TryStart = tryStart;
            return Part("Prologue");
        }

        public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncLocals locals, RuntimeAsyncFrameSlots? frames,
            CilBodyLocal? frame, RuntimeAsyncRoutes routes, CilBodyLabel start)
        {
            (Frames, Routes, Start) = (frames, routes, start);
            return Part("Entry");
        }

        public ImmutableArray<CilBodyElement> Rewrite(RuntimeAsyncRewriteRequest request) => Part("Body");

        public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncMethod method, RuntimeAsyncLocals locals,
            RuntimeAsyncExits exits, RuntimeAsyncGuard guard, bool neverSuspends)
        {
            NeverSuspends.Add(neverSuspends);
            return Part("Exits");
        }

        private static ImmutableArray<CilBodyElement> Part(string name) => [CilBodyElements.Call(Method(name))];
    }
}
