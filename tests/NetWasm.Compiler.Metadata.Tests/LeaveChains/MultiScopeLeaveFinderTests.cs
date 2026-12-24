// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class MultiScopeLeaveFinderTests
{
    private readonly MultiScopeLeaveFinder _finder = new();

    [Fact]
    public void FindsTheLeavesThatExitMoreThanOneScopeInnermostFirst()
    {
        var exits = _finder.Find(Nested, NestedScopes, NestedInnermost);

        Assert.Equal([1, 3], exits.Keys.Order());
        Assert.Equal([1, 0], exits[1].Scopes);
        Assert.Equal([2, 0], exits[3].Scopes);
        Assert.Equal([5, 5], exits.Values.Select(exit => exit.Target));
    }

    [Fact]
    public void ALeaveOutOfOneScopeIsLeftOut()
    {
        ImmutableArray<CilInstruction> instructions =
            [At(0, CilOperation.Nop), At(1, CilOperation.Leave, 3), At(2, CilOperation.EndFinally), At(3, CilOperation.Return)];
        var scopes = new ExceptionScopes([new(0, 2), new(2, 3)], [-1, -1], [0, 0]);

        Assert.Empty(_finder.Find(instructions, scopes, [0, 0, 1, -1]));
    }

    [Fact]
    public void ALeaveWithinItsScopeExitsNone()
    {
        ImmutableArray<CilInstruction> instructions = [At(0, CilOperation.Leave, 1), At(1, CilOperation.Nop), At(2, CilOperation.Return)];
        var scopes = new ExceptionScopes([new(0, 2)], [-1], [0]);

        Assert.Empty(_finder.Find(instructions, scopes, [0, 0, -1]));
    }

    [Fact]
    public void ALeaveOutsideEveryScopeExitsNone()
    {
        ImmutableArray<CilInstruction> instructions = [At(0, CilOperation.Leave, 2), At(1, CilOperation.Nop), At(2, CilOperation.Return)];
        var scopes = new ExceptionScopes([new(1, 2)], [-1], [0]);

        Assert.Empty(_finder.Find(instructions, scopes, [-1, 0, -1]));
    }

    [Fact]
    public void OnlyALeaveWithATargetCounts()
    {
        ImmutableArray<CilInstruction> instructions = [At(0, CilOperation.Leave), At(1, CilOperation.Branch, 2), At(2, CilOperation.Return)];
        var scopes = new ExceptionScopes([new(0, 2), new(0, 1)], [-1, 0], [0, 1]);

        Assert.Empty(_finder.Find(instructions, scopes, [1, 1, -1]));
    }
}
