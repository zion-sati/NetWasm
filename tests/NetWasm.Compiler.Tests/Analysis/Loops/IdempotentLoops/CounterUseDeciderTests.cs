// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.IdempotentLoops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.IdempotentLoops;

public sealed class CounterUseDeciderTests
{
    [Fact]
    public void TheLoopsOwnAccessesCount() => Assert.True(Decide(CilOperation.LoadLocal, 4));

    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadLocalAddress)]
    [InlineData(CilOperation.StoreLocal)]
    public void AnyOtherAccessOfTheCounterDoesNot(CilOperation operation) => Assert.False(Decide(operation, 0));

    // An argument of the counter's number is another variable.
    [Fact]
    public void AnArgumentIsNotTheCounter() => Assert.True(Decide(CilOperation.LoadArgument, 0));

    private static bool Decide(CilOperation operation, int local)
    {
        var (body, loop) = IdempotentLoopFixture.Counted(code => code.Local(operation, local));
        return new CounterUseDecider().IsUsedOnlyToCount(body.Instructions, loop);
    }
}
