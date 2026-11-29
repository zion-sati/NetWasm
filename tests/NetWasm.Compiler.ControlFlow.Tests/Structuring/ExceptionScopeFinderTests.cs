// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// The scope of a group that holds another: its try, a clause's filter or a clause's handler, by its kind, its clause and
// its range; none where the other lies in none of them.
public sealed class ExceptionScopeFinderTests
{
    // try [10, 20), a filter [20, 30) with its handler [30, 40), then a catch handler [40, 50).
    private static readonly ExceptionGroupSource Container = new(10, 10,
    [
        new(CilExceptionRegionKind.Filter, 10, 10, 30, 10, null, 20),
        new(CilExceptionRegionKind.Catch, 10, 10, 40, 10, null, null),
    ]);

    [Theory]
    [InlineData(12, "Protected", -1, 10, 20)]
    [InlineData(22, "Filter", 0, 20, 30)]
    [InlineData(32, "Handler", 0, 30, 40)]
    [InlineData(42, "Handler", 1, 40, 50)]
    public void AHeldGroupLiesInOneScope(int tryOffset, string kind, int clause, int start, int end)
    {
        var scope = new ExceptionScopeFinder().Find(Container, Inner(tryOffset));

        Assert.Equal((Enum.Parse<ExceptionScopeKind>(kind), clause, start, end),
            (scope!.Value.Kind, scope.Value.ClauseIndex, scope.Value.Start, scope.Value.End));
    }

    [Fact]
    public void AGroupOutsideEveryScopeHasNone() => Assert.Null(new ExceptionScopeFinder().Find(Container, Inner(60)));

    private static ExceptionGroupSource Inner(int tryOffset) =>
        new(tryOffset, 2, [new(CilExceptionRegionKind.Catch, tryOffset, 2, tryOffset + 2, 2, null, null)]);
}
