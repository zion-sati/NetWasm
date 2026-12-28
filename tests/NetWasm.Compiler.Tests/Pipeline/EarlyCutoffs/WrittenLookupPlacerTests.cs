// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class WrittenLookupPlacerTests
{
    private static readonly AskedMember s_compiled = new(MemberLookupKind.Field, "Compiled"), s_earlier = new(MemberLookupKind.Method, "Earlier"), s_new = new(MemberLookupKind.Property, "New");

    [Fact]
    public void TheNextEditKnowsWhatThisOneLooksUp()
    {
        var kept = LookedUpMemberObstacleFinderTests.Kept([s_compiled], [s_earlier]);

        Assert.Equal([s_earlier, s_new], new WrittenLookupPlacer().Place(kept, Asking(s_new, s_compiled, s_earlier, s_new)).Facts.PatchLedger!.AskedMembers);
        Assert.Same(kept, new WrittenLookupPlacer().Place(kept, Asking(s_earlier, s_compiled)));
    }

    // No edit follows one of a build without hot reload in the same process.
    [Fact]
    public void ABuildWithoutHotReloadKeepsNone()
    {
        var kept = LookedUpMemberObstacleFinderTests.Kept([], null);

        Assert.Same(kept, new WrittenLookupPlacer().Place(kept, Asking(s_new)));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("kept", () => new WrittenLookupPlacer().Place(null!, Asking()));
        Assert.Throws<ArgumentNullException>("written", () => new WrittenLookupPlacer().Place(LookedUpMemberObstacleFinderTests.Kept([], []), null!));
    }

    private static WrittenMethods Asking(params AskedMember[] members)
    {
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(analysis.Body.Body with { AskedMembers = [.. members] });
        return Written(Edited(analysis with { Body = new(analysis.Method, analysis.Body.ControlFlow with { Graph = graph }) }));
    }
}
