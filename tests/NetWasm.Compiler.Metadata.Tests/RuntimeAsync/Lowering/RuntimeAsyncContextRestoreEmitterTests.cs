// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncContextRestoreEmitterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();

    [Fact]
    public void CallsTheHelperWithTheCapturedContextsUnlessNoneChanged()
    {
        var locals = Locals();

        var elements = new RuntimeAsyncContextRestoreEmitter(() => _members).Emit(locals, "Restore");

        Assert.Equal(
        [
            "LoadStaticField Made", "BranchIfFalse #1", "LoadLocal mode", "LoadLocal execution", "LoadLocal token",
            "LoadLocal synchronization", "Call Restore", "Mark #1",
        ], Text(elements, Names(locals)));
    }

    [Fact]
    public void RequiresItsCollaborators() =>
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncContextRestoreEmitter(null!));
}
