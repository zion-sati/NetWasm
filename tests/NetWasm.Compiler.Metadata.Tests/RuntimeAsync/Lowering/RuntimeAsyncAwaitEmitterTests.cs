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

public sealed class RuntimeAsyncAwaitEmitterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();
    private readonly FakeAwaitSteps _steps = new();

    private RuntimeAsyncAwaitEmitter Emitter() => new(() => _members, _steps, _steps, _steps, _steps, _steps, _steps);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SavesSubscribesAndReturnsWhereTheAwaitCannotCompleteAtOnce(bool outlined, bool isVirtual)
    {
        CilBodyLocal first = new(Integer), second = new(Reference);
        var site = Site(2, 0) with
        {
            Temporary = new(Task()),
            Spills = [first, second],
            VirtualCallOffset = isVirtual ? 0 : null,
        };
        var frame = new CilBodyLocal(Class("Frame"));
        var locals = Locals();
        var request = new RuntimeAsyncAwaitRequest(site, Lowered(), new(Class("Frame"), [], []), frame, locals, outlined,
            [CilBodyElements.Op(CilOperation.Nop)], 9);

        var elements = Emitter().Emit(request);

        string[] path = outlined ? ["Call SuspendPath"] : [];
        // The state clears before VirtualResumed, which throws the exception of an override's faulted task: a handler of
        // the method's own that catches it must not enter a protected block or loop that dispatches to its await.
        string[] resumed = isVirtual
            ? ["LoadLocalAddress temporary", "Call VirtualResumed(System.Threading.Tasks.Task)"]
            : [];
        Assert.Equal(
        [
            "StoreLocal temporary", "StoreLocal second", "StoreLocal first", "Call Check", "LoadInt32 1",
            "StoreLocal suspending", .. path, "Call Create", "Call Save", "Call Subscribe", "Nop", "Mark resume",
            "Call Restore", "LoadInt32 0", "StoreLocal state", .. resumed, "Mark done", "LoadLocal first",
            "LoadLocal second", "Call Take",
        ], Text(elements, Names(locals, (site.Temporary, "temporary"), (first, "first"), (second, "second"),
            (site.Resume, "resume"), (_steps.Done!, "done"))));
        Assert.Equal(9, elements[0].Source);
        Assert.Same(request.Method.Resumes, _steps.Resumes);
        Assert.Same(frame, _steps.Frame);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Func<IRuntimeAsyncMemberResolver> members = () => _members;

        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncAwaitEmitter(null!, _steps, _steps, _steps, _steps, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncAwaitEmitter(members, null!, _steps, _steps, _steps, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncAwaitEmitter(members, _steps, null!, _steps, _steps, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncAwaitEmitter(members, _steps, _steps, null!, _steps, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncAwaitEmitter(members, _steps, _steps, _steps, null!, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncAwaitEmitter(members, _steps, _steps, _steps, _steps, null!, _steps));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncAwaitEmitter(members, _steps, _steps, _steps, _steps, _steps, null!));
    }

    // Each step marks its place with a call of its own name.
    private sealed class FakeAwaitSteps : IRuntimeAsyncCompletionCheckEmitter, IRuntimeAsyncFrameCreationEmitter,
        IRuntimeAsyncFrameSaveEmitter, IRuntimeAsyncSubscriptionEmitter, IRuntimeAsyncFrameRestoreEmitter,
        IRuntimeAsyncResultTakeEmitter
    {
        public CilBodyLabel? Done { get; private set; }

        public MethodInstanceModel? Resumes { get; private set; }

        public CilBodyLocal? Frame { get; private set; }

        public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, CilBodyLabel done)
        {
            Done = done;
            return Step("Check");
        }

        public ImmutableArray<CilBodyElement> Emit(CilBodyLocal frame, RuntimeAsyncFrameSlots frames, MethodInstanceModel resumes)
        {
            (Frame, Resumes) = (frame, resumes);
            return Step("Create");
        }

        ImmutableArray<CilBodyElement> IRuntimeAsyncFrameSaveEmitter.Emit(
            RuntimeAsyncSite site, RuntimeAsyncFrameSlots frames, CilBodyLocal frame) => Step("Save");

        public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, CilBodyLocal frame) => Step("Subscribe");

        ImmutableArray<CilBodyElement> IRuntimeAsyncFrameRestoreEmitter.Emit(
            RuntimeAsyncSite site, RuntimeAsyncFrameSlots frames, CilBodyLocal frame) => Step("Restore");

        public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site) => Step("Take");

        private static ImmutableArray<CilBodyElement> Step(string name) => [CilBodyElements.Call(Method(name))];
    }
}
