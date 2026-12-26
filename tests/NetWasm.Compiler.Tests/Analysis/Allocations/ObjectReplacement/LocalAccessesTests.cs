// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class LocalAccessesTests
{
    // An argument of the same number is another variable.
    [Fact]
    public void EachLocalsInstructionsAreGivenInOrder()
    {
        var accesses = new LocalAccesses(Body(new CilBuilder().Copy(1, 0).Load(0).Op(CilOperation.LoadArgument, new CilOperand.Index(0))
            .Local(CilOperation.LoadLocalAddress, 1).Return()));

        Assert.Equal([1, 2], accesses.Of(0));
        Assert.Equal([0, 1, 2, 4], accesses.Of(new HashSet<int> { 1, 0, 9 }));
        Assert.Empty(accesses.Of(9));
    }
}
