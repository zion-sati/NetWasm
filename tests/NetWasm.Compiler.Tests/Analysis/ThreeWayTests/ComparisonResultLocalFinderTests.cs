// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ThreeWayTests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ThreeWayTests;

public sealed class ComparisonResultLocalFinderTests
{
    [Fact]
    public void OnlyALocalStoredOnceFromASelectHoldsAResult()
    {
        var code = new IntegerCode()
            .Compare(0, 1).Store(0)
            .Compare(0, 1).Store(1).Compare(1, 2).Store(1)
            .Compare(0, 1).Store(2).Op(CilOperation.LoadLocalAddress, 2).Op(CilOperation.Pop)
            .Arg(0).Store(3)
            .Compare(0, 1).Store(4)
            .Ld(0).Op(CilOperation.Return);

        Assert.Equal([0, 4], new ComparisonResultLocalFinder().Find(code.Body([.. Enumerable.Repeat(CliValueKind.I4, 5)]).Instructions).Order());
    }
}
