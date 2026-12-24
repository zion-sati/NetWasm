// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncCompletionCheckEmitterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();
    private readonly FakeAwaitedReads _reads = new();
    private readonly CilBodyLabel _done = new();

    private RuntimeAsyncCompletionCheckEmitter Emitter() => new(() => _members, _reads);

    [Theory]
    [InlineData("direct", new[] { "Call IsSuspending", "BranchIfFalse done" })]
    [InlineData("virtual", new[]
    {
        "LoadLocalAddress temporary", "Call VirtualDone(System.Threading.Tasks.Task)", "BranchIfTrue done",
    })]
    [InlineData("awaiter", new string[0])]
    [InlineData("leaf", new[] { "Nop", "BranchIfTrue done" })]
    public void SkipsTheSuspensionOfAnAwaitThatIsDone(string shape, string[] expected)
    {
        var site = Site(1, 0) with
        {
            Temporary = new(Task()),
            DirectCallOffset = shape == "direct" ? 0 : null,
            VirtualCallOffset = shape == "virtual" ? 0 : null,
            IsAwaiter = shape == "awaiter",
        };

        var elements = Emitter().Emit(site, _done);

        Assert.Equal(expected, Text(elements, (site.Temporary, "temporary"), (_done, "done")));
        Assert.Equal(shape == "leaf" ? ["IsCompleted"] : [], _reads.Names);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncCompletionCheckEmitter(null!, _reads));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncCompletionCheckEmitter(() => _members, null!));
    }
}
