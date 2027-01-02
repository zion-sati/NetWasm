// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

public sealed class LoopGuardFinderTests
{
    [Fact]
    public void ABodyOfNoInstructionsHasNoGuard() =>
        Assert.Null(new LoopGuardFinder().Find(new ElementwiseLoopHeader(0, [], [], [0])));
}
