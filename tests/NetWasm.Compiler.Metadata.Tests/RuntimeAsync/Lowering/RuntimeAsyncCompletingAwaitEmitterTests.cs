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

public sealed class RuntimeAsyncCompletingAwaitEmitterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();

    private RuntimeAsyncCompletingAwaitEmitter Emitter() => new(() => _members);

    [Theory]
    [InlineData(false, false, new[] { "Pop", "Call TakeVoid" })]
    [InlineData(true, false, new[] { "Pop", "Call TakeResult<Sample.Color>" })]
    [InlineData(true, true, new[] { "Call TakeReturned<Sample.Color>" })]
    public void TakesWhatTheCompletedCallLeft(bool hasResult, bool returned, string[] expected)
    {
        var site = Site(1, 0) with
        {
            Await = Method("Await", hasResult ? Class("Color") : Nothing, [Task()]),
            TakesReturned = returned,
        };

        var elements = Emitter().Emit(site, 7);

        Assert.Equal(expected, Text(elements));
        Assert.Equal(7, Assert.IsType<CilBodyElement.Instruction>(elements[0]).Source);
    }

    [Fact]
    public void RequiresItsCollaborators() =>
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncCompletingAwaitEmitter(null!));
}
