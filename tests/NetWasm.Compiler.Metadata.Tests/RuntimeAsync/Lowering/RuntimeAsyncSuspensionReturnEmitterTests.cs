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

public sealed class RuntimeAsyncSuspensionReturnEmitterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();
    private readonly FakeContextRestores _restores = new();

    [Theory]
    [InlineData(false, false, "Call Suspended")]
    [InlineData(true, false, "Call VirtualSuspended")]
    [InlineData(false, true, "Call Suspended<Sample.Color>")]
    public void ReturnsTheTaskOfTheSuspendedActivation(bool isVirtual, bool hasResult, string call)
    {
        var locals = Locals();
        var method = Lowered(isVirtual, hasResult ? Class("Color") : null);

        var elements = new RuntimeAsyncSuspensionReturnEmitter(() => _members, _restores)
            .Emit(method, locals, CilBodyElements.Op(CilOperation.Return));

        Assert.Equal(["LoadLocal mode", call, "StoreLocal returned", "Nop", "LoadLocal returned", "Return"],
            Text(elements, Names(locals)));
        Assert.Equal("RestoreContextsOnSuspension", Assert.Single(_restores.Helpers));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSuspensionReturnEmitter(null!, _restores));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSuspensionReturnEmitter(() => _members, null!));
    }
}
