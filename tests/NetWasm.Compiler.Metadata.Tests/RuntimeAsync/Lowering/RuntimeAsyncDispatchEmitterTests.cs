// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncDispatchEmitterTests
{
    private readonly RuntimeAsyncDispatchEmitter _dispatch = new();
    private readonly CilBodyLocal _state = new(Integer);
    private readonly CilBodyLabel _first = new();
    private readonly CilBodyLabel _second = new();

    [Fact]
    public void EndsInABranchToNextWhereAStateGoesOnThere()
    {
        var text = Emit([(1, _second), (2, _first), (3, _first)], next: _second);

        Assert.Equal(
        [
            "LoadLocal state", "LoadInt32 2", "BranchIfEqual first",
            "LoadLocal state", "LoadInt32 3", "BranchIfEqual first",
            "Branch second",
        ], text);
    }

    [Fact]
    public void TestsNoneOfTheTargetMostStatesShare()
    {
        var text = Emit([(1, _first), (2, _second), (3, _second)], next: new());

        Assert.Equal(["LoadLocal state", "LoadInt32 1", "BranchIfEqual first", "Branch second"], text);
    }

    [Theory]
    [InlineData(1, 2, "second", "Branch first")]
    [InlineData(2, 1, "first", "Branch second")]
    public void BreaksATieByTheLowestState(int first, int second, string tested, string fallback)
    {
        var text = Emit([(first, _first), (second, _second)], next: new());

        Assert.Equal(["LoadLocal state", "LoadInt32 2", $"BranchIfEqual {tested}", fallback], text);
    }

    private string[] Emit((int State, CilBodyLabel Target)[] targets, CilBodyLabel next) => Text(
        _dispatch.Emit(_state, targets, next), (_state, "state"), (_first, "first"), (_second, "second"));
}
