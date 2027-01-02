// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Reductions;
using NetWasm.Compiler.Analysis.SettledPrograms;

namespace NetWasm.Compiler.Tests.Analysis.SettledPrograms;

public sealed class CutReductionSelectorTests
{
    private static readonly IReachableProgramReducer Every = new ReachableProgramReductionChain(new NewReferenceDetector(), [], []);
    private static readonly IReachableProgramReducer Cuts = new ReachableProgramReductionChain(new NewReferenceDetector(), [], []);

    [Fact]
    public void RunsOnlyTheCuts() => Assert.Same(Cuts, new CutReductionSelector().Select(Every, Cuts));

    [Fact]
    public void NeedsBoth()
    {
        Assert.Throws<ArgumentNullException>("every", () => new CutReductionSelector().Select(null!, Cuts));
        Assert.Throws<ArgumentNullException>("cuts", () => new CutReductionSelector().Select(Every, null!));
    }
}
