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

public sealed class RuntimeAsyncExitEmitterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();
    private readonly FakeContextRestores _restores = new();
    private readonly Returns _returns = new();

    private RuntimeAsyncExitEmitter Emitter(bool returnsValue = false) =>
        new(() => _members, _restores, _returns, new Returned(returnsValue));

    [Theory]
    [InlineData(false, false, false, "Call Complete")]
    [InlineData(true, false, false, "Call VirtualComplete")]
    [InlineData(false, true, false, "Call Complete<Sample.Color>")]
    [InlineData(false, true, true, "Call CompleteReturning<Sample.Color>")]
    public void CompletesTheTaskWithTheResult(bool isVirtual, bool hasResult, bool returnsValue, string call)
    {
        var method = Lowered(isVirtual, hasResult ? Class("Color") : null);
        var locals = Locals(hasResult);
        var exits = new RuntimeAsyncExits();

        var elements = Emitter(returnsValue).Emit(method, locals, exits, Guard(guarded: false), neverSuspends: false);

        string[] result = hasResult ? ["LoadLocal result"] : [];
        Assert.Equal(["Call Catch", "Mark completion", "Nop", .. result, "LoadLocal mode", call, "Return", "Call FaultExit"],
            Text(elements, Names(locals, (exits.Completion, "completion"), ((object?)locals.Result ?? new object(), "result"))));
        Assert.Equal(["RestoreContexts"], _restores.Helpers);
    }

    // The catch's resumed path leaves through the suspension exit, which a body without a catch or a suspension has no use for.
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public void AddsTheSuspensionExitForACatchThatResumedExecutionLeaves(bool guarded, bool neverSuspends, bool added)
    {
        var exits = new RuntimeAsyncExits();
        var locals = Locals();

        var elements = Emitter().Emit(Lowered(), locals, exits, Guard(guarded), neverSuspends);

        var text = Text(elements, Names(locals, (exits.Completion, "completion"), (exits.Suspension, "suspension")));
        string[] exit = added ? ["Mark suspension", "Call Suspension"] : [];
        Assert.Equal(["Return", .. exit, "Call FaultExit"], text[Array.IndexOf(text, "Return")..]);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Func<IRuntimeAsyncMemberResolver> members = () => _members;
        var returned = new Returned(false);

        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncExitEmitter(null!, _restores, _returns, returned));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncExitEmitter(members, null!, _returns, returned));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncExitEmitter(members, _restores, null!, returned));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncExitEmitter(members, _restores, _returns, null!));
    }

    private static RuntimeAsyncGuard Guard(bool guarded) => new([], [CilBodyElements.Call(Method("Catch"))],
        [CilBodyElements.Call(Method("FaultExit"))],
        guarded ? new(CilExceptionRegionKind.Catch, new(), new(), new(), new()) : null, false);

    private sealed class Returned(bool result) : IReturnedResultChecker
    {
        public bool Check(MethodInstanceModel method) => result;
    }

    private sealed class Returns : IRuntimeAsyncSuspensionReturnEmitter
    {
        public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncMethod method, RuntimeAsyncLocals locals, CilBodyElement leave) =>
            [CilBodyElements.Call(Method("Suspension"))];
    }
}
