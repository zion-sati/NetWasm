// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncLocalBuilderTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclaresTheLocalsOfTheLoweredBody(bool hasResult)
    {
        var method = Method("Run", Task());
        var lowered = new RuntimeAsyncMethod(method, method, method, Task(), RuntimeAsyncAwaits.ResultShape.Task,
            hasResult ? Integer : null, []);

        var locals = new RuntimeAsyncLocalBuilder(() => _members).Build(lowered);

        Assert.Equal(Class("TakeCallMode"), locals.Mode.Type);
        Assert.Equal(Class("CaptureExecution"), locals.Execution.Type);
        Assert.Equal(Class("CaptureSynchronization"), locals.Synchronization.Type);
        Assert.All(new[] { locals.Direct, locals.Token, locals.State, locals.Suspending },
            local => Assert.Equal(Integer, local.Type));
        Assert.Equal(Task(), locals.Returned.Type);
        Assert.Equal(Task(), locals.Faulted.Type);
        Assert.Equal(CliTypeIdentity.FromDefinition(_members.Exception), locals.Exception.Type);
        Assert.Same(_members.ContextsChanged, locals.ContextsChanged.Value);
        Assert.Equal(hasResult ? Integer : null, locals.Result?.Type);
        Assert.Equal(["TakeCallMode", "CaptureExecution", "CaptureSynchronization"], _members.Asked);
    }

    [Fact]
    public void SkipsToALabelUnlessTheProgramChangedAContext()
    {
        var method = Method("Run", Task());
        var locals = new RuntimeAsyncLocalBuilder(() => _members).Build(
            new(method, method, method, Task(), RuntimeAsyncAwaits.ResultShape.Task, null, []));
        var skip = new CilBodyLabel();

        Assert.Equal(["LoadStaticField Made", "BranchIfFalse skip"],
            Text(locals.UnlessContextsChanged(skip), (skip, "skip")));
    }

    [Fact]
    public void RequiresItsCollaborators() => Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncLocalBuilder(null!));
}
