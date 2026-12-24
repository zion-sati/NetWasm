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

public sealed class RuntimeAsyncPrologueEmitterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StartsAnActivationAndCapturesItsContextsIfAnyChanged(bool hasFrame)
    {
        var locals = Locals();
        var frame = hasFrame ? new CilBodyLocal(Class("Frame")) : null;
        var start = new CilBodyLabel();

        var elements = new RuntimeAsyncPrologueEmitter(() => _members)
            .Emit(locals, frame, [CilBodyElements.Op(CilOperation.Duplicate)], start);

        string[] cleared = hasFrame ? ["LoadNull", "StoreLocal frame"] : [];
        Assert.Equal(
        [
            .. cleared, "LoadInt32 0", "StoreLocal state", "LoadInt32 0", "StoreLocal suspending", "Duplicate",
            "LoadStaticField Made", "BranchIfFalse #1", "Call CaptureExecution", "StoreLocal execution",
            "Call CapturedToken", "StoreLocal token", "Call CaptureSynchronization", "StoreLocal synchronization",
            "Mark #1", "Nop", "Mark start",
        ], Text(elements, Names(locals, (start, "start"), ((object?)frame ?? new object(), "frame"))));
    }

    [Fact]
    public void RequiresItsCollaborators() => Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncPrologueEmitter(null!));
}
