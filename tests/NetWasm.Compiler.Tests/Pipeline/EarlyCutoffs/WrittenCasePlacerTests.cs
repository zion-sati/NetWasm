// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class WrittenCasePlacerTests
{
    private static readonly UnitMethodInstance First = new(Method(0x06000001).Definition.Key, []), Second = new(Method(0x06000002).Definition.Key, []);
    private static readonly UnitTypeCases Kept = new(UnitTypeCaseReason.VirtualCall, UnitDeclarationCodec.Of(Method(0x06000003)), [First]),
        Shared = new(UnitTypeCaseReason.SharedVirtualCall, UnitDeclarationCodec.Of(Method(0x06000003)), []),
        Earlier = new(UnitTypeCaseReason.UninitializedObjects, null, [First]);

    // The next edit asks for the code of the last whole compile and of every edit since.
    [Fact]
    public void TheCasesThatAnEditAddsJoinTheLedger()
    {
        UnitTypeCases added = new(UnitTypeCaseReason.UninitializedObjects, null, [First, Second]);

        Assert.Equal([Earlier, added, Shared], Place(new PatchLedger(0, 0, 1, 11, 20) { TypeCases = [Earlier] }, Kept, added, Shared).Facts.PatchLedger!.TypeCases);
    }

    // A method that puts one enum into text may put another into text after an edit.
    [Fact]
    public void ACaseForAnotherEnumIsNew()
    {
        UnitTypeCases had = new(UnitTypeCaseReason.NamedEnumText, null, [First]) { Enum = new(new("App"), 0x02000003) }, added = had with { Enum = new(new("App"), 0x02000004) };

        Assert.Equal([had, added], Place(new PatchLedger(0, 0, 1, 11, 20) { TypeCases = [had] }, had, added).Facts.PatchLedger!.TypeCases);
    }

    [Fact]
    public void AnEditWithoutNewOnesChangesNothing()
    {
        var kept = KeptWith(new PatchLedger(0, 0, 1, 11, 20) { TypeCases = [Earlier] });

        Assert.Same(kept, Placer(Kept, Earlier).Place(kept, Written(Edited()), EditedMethodFixtures.Metadata()));
        Assert.Null(Place(null, Shared).Facts.PatchLedger);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("cases", () => new WrittenCasePlacer(null!));
        Assert.Throws<ArgumentNullException>("kept", () => Placer().Place(null!, Written(Edited()), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("written", () => Placer().Place(KeptWith(null), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => Placer().Place(KeptWith(null), Written(Edited()), null!));
    }

    private static WrittenCasePlacer Placer(params UnitTypeCases[] found) => new(new Reader(found));

    private static KeptCompilation Place(PatchLedger? ledger, params UnitTypeCases[] found) => Placer(found).Place(KeptWith(ledger), Written(Edited()), EditedMethodFixtures.Metadata());

    private static KeptCompilation KeptWith(PatchLedger? ledger) => RoundFixtures.Kept(Program() with { TypeCases = [Kept] }, ledger);

    private sealed class Reader(UnitTypeCases[] found) : ITypeCaseReader
    {
        public ImmutableArray<UnitTypeCases> Read(IEnumerable<ManagedMethodBody> methods, IReadOnlyDictionary<string, DispatchCallSiteModel> sites, ProgramMetadataServices metadata) => [.. found];
    }
}
