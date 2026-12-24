// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncResultTakeEmitterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();
    private readonly FakeAwaitedReads _reads = new();

    private RuntimeAsyncResultTakeEmitter Emitter() => new(() => _members, _reads);

    [Theory]
    [InlineData("direct", false, new[] { "Call TakeVoid" })]
    [InlineData("direct", true, new[] { "Call TakeResult<Sample.Color>" })]
    [InlineData("virtual", false, new[] { "Call VirtualVoid" })]
    [InlineData("virtual", true, new[] { "Call VirtualResult<Sample.Color>" })]
    [InlineData("awaiter", false, new string[0])]
    [InlineData("leaf", true, new[] { "Nop" })]
    public void TakesTheResultWhereTheAwaitedLeftIt(string shape, bool hasResult, string[] expected)
    {
        var site = Site(1, 0) with
        {
            Await = Method("Await", hasResult ? Class("Color") : Nothing, [Task()]),
            DirectCallOffset = shape == "direct" ? 0 : null,
            VirtualCallOffset = shape == "virtual" ? 0 : null,
            IsAwaiter = shape == "awaiter",
        };

        var elements = Emitter().Emit(site);

        Assert.Equal(expected, Text(elements));
        Assert.Equal(shape == "leaf" ? ["GetResult"] : [], _reads.Names);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncResultTakeEmitter(null!, _reads));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncResultTakeEmitter(() => _members, null!));
    }
}
