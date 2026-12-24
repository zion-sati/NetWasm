// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class InnermostScopeFinderTests
{
    private readonly InnermostScopeFinder _finder = new();

    [Fact]
    public void FindsTheScopeHoldingEachInstruction() =>
        Assert.Equal(NestedInnermost, _finder.Find(Nested, NestedScopes));

    [Fact]
    public void ABlockThatDoesNotHoldTheNextOneClosesWhenThatOpens()
    {
        ImmutableArray<CilInstruction> instructions = [.. Enumerable.Range(0, 6).Select(offset => At(offset, CilOperation.Nop))];
        var scopes = new ExceptionScopes(
            [new(0, 2), new(1, 4), new(2, 4), new(4, 5)],
            [-1, -1, 1, -1],
            [0, 0, 1, 0]);

        Assert.Equal([0, 1, 2, 2, 3, -1], _finder.Find(instructions, scopes));
    }

    [Fact]
    public void ABlockOverBeforeTheNextInstructionHoldsNothing()
    {
        ImmutableArray<CilInstruction> instructions = [At(0, CilOperation.Nop), At(5, CilOperation.Return)];
        var scopes = new ExceptionScopes([new(1, 2)], [-1], [0]);

        Assert.Equal([-1, -1], _finder.Find(instructions, scopes));
    }

    [Fact]
    public void ABodyWithoutScopesIsOutsideThemAll() =>
        Assert.Equal([-1, -1], _finder.Find([At(0, CilOperation.Nop), At(1, CilOperation.Return)], new ExceptionScopes([], [], [])));
}
