// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class BranchOperandCounterTests
{
    [Fact]
    public void CountsTheBranchesThatEnterEachOffset()
    {
        var counted = new BranchOperandCounter().Count(Body(Numbered(
            Target(CilOperation.BranchIfTrue, 2), Target(CilOperation.Branch, 2), Target(CilOperation.Branch, 0))).Instructions);

        Assert.Equal(new Dictionary<int, int> { [2] = 2, [0] = 1 }, counted);
    }
}
