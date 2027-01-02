// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class GivenStaticConstructorJoinerTests
{
    private static readonly GivenStaticConstructor Earlier = new(new(App, 0x06000004), []), Now = new(new(App, 0x06000005), [new(App, 0x04000001)]);

    [Fact]
    public void TheNextEditKnowsThoseOfThisOne()
    {
        List<object?[]> asked = [];
        var (request, metadata) = (RoundFixtures.Request(), EditedMethodFixtures.Metadata());
        var ledger = new PatchLedger(100, 200, 1, 10, 20) { StaticConstructors = [Earlier] };

        var joined = Joiner(asked).Join(RoundFixtures.Kept(ledger: ledger), request, metadata);

        Assert.Equal([Earlier, Now], joined.Facts.PatchLedger!.StaticConstructors);
        Assert.Equal((100, 10), (joined.Facts.PatchLedger.NextAddress, joined.Facts.PatchLedger.NextFunction));
        Assert.Equal([request.Inputs, ledger.StaticConstructors, metadata], Assert.Single(asked));
    }

    // A build without hot reload has no edits to follow.
    [Fact]
    public void ACompileWithoutALedgerStaysTheSame()
    {
        var kept = RoundFixtures.Kept();

        Assert.Same(kept, new GivenStaticConstructorJoiner(StageFixtures.Silent<IGivenStaticConstructorReader>()).Join(kept, RoundFixtures.Request(), EditedMethodFixtures.Metadata()));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (joiner, kept, request) = (Joiner([]), RoundFixtures.Kept(), RoundFixtures.Request());

        Assert.Throws<ArgumentNullException>("constructors", () => new GivenStaticConstructorJoiner(null!));
        Assert.Throws<ArgumentNullException>("kept", () => joiner.Join(null!, request, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("request", () => joiner.Join(kept, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => joiner.Join(kept, request, null!));
    }

    private static GivenStaticConstructorJoiner Joiner(List<object?[]> asked) =>
        new(StageFixtures.Recording<IGivenStaticConstructorReader>(asked, ImmutableArray.Create(Earlier, Now)));
}
