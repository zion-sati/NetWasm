// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

public sealed class ByRefLoopExitFinderTests
{
    [Fact]
    public void ReadsWhereControlGoesOnLeavingTheLoop()
    {
        var code = Numbered(I(CilOperation.Nop), Jump(CilOperation.BranchIfTrue, 2), Jump(CilOperation.BranchIfTrue, 4),
            Jump(CilOperation.Branch, 0), I(CilOperation.Return));
        var indices = Enumerable.Range(0, code.Length).ToDictionary(static index => index);

        Assert.Equal([4, 4, 0], new ByRefLoopExitFinder().Find(code, indices, head: 1, back: 3));
    }
}
