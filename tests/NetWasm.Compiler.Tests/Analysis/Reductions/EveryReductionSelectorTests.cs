// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Reductions;

namespace NetWasm.Compiler.Tests.Analysis.Reductions;

public sealed class EveryReductionSelectorTests
{
    private static readonly IReachableProgramReducer Every = new ReachableProgramReductionChain(new NewReferenceDetector(), [], []);
    private static readonly IReachableProgramReducer Cuts = new ReachableProgramReductionChain(new NewReferenceDetector(), [], []);

    [Fact]
    public void RunsEveryReduction() => Assert.Same(Every, new EveryReductionSelector().Select(Every, Cuts));

    [Fact]
    public void NeedsBoth()
    {
        Assert.Throws<ArgumentNullException>("every", () => new EveryReductionSelector().Select(null!, Cuts));
        Assert.Throws<ArgumentNullException>("cuts", () => new EveryReductionSelector().Select(Every, null!));
    }
}
