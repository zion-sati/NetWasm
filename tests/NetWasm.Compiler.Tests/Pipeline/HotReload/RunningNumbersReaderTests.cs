// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class RunningNumbersReaderTests
{
    private static readonly EntityKey Field = new(new("App"), 0x04000007);
    private static readonly StaticDataKey Literal = new(StaticDataKind.StringLiteral, "hi");

    // What edits the last compile served alone added is in the ledger, after what the compile before them numbered.
    [Fact]
    public void WhatEditsAddedJoinsTheProgramsNumbers()
    {
        var ledger = new PatchLedger(500, 900, 12, 40, 90)
        {
            Strings = [new([.. "hi".Select(static unit => (ushort)unit)], 480)],
            StaticFields = [new(Field, null, 440, 24, [448, 456])],
            Functions = [new(new(SymbolNumberingFixtures.New), 38), new(new(SymbolNumberingFixtures.Generic, "G<int>"), 39)],
            Dispatches = [new("Object::ToString", 36)],
            Filters = [new("Run@4:ab", 6)],
            Initializers = [new(new(SymbolNumberingFixtures.New), 38, 37, 476), new(new(new(new("App"), 0x060000FF)), 38, 37, 472)],
            Types = [new(CliTypeIdentity.Named(new("App"), "Some", "Added", false), 7, []) { TypeObject = 484 }, new(CliTypeIdentity.Named(new("App"), "Some", "Plain", false), 8, [])],
        };

        var numbers = Read(ledger, new() { Functions = ImmutableDictionary<string, int>.Empty.Add("method:A", 3), NextFunction = 37, StaticRoots = [16], Filters = ImmutableDictionary<string, int>.Empty.Add("Run@4:aa", 5) });

        Assert.Equal([("Run@4:aa", 5), ("Run@4:ab", 6)], numbers.Filters.OrderBy(static filter => filter.Value).Select(static filter => (filter.Key, filter.Value)));
        Assert.Equal((500, 40), (numbers.NextAddress, numbers.NextFunction));
        Assert.Equal(new(480, 20), numbers.StaticData[Literal]);
        Assert.Equal(new(440, 24), numbers.StaticData[new(StaticDataKind.StaticField, Field.ToString())]);
        Assert.Equal(new(484, 16), Assert.Single(numbers.StaticData, static piece => piece.Key.Kind == StaticDataKind.TypeObject).Value);
        Assert.True(numbers.StaticData.ContainsKey(new(StaticDataKind.TypeObject, ledger.Types[0].Identity.CanonicalName)));
        Assert.Equal(new(476, 4), numbers.StaticData[new(StaticDataKind.StaticInitializerGuard, StaticInitializerGuard.KeyFor(SymbolNumberingFixtures.New))]);
        Assert.Equal([16, 448, 456], numbers.StaticRoots);
        Assert.Equal([("method:A", 3), ("virtual-dispatch:Object::ToString", 36), ("static-initializer:New", 37), ("method:New", 38), ("method:G<int>", 39)],
            numbers.Functions.OrderBy(static function => function.Value).Select(static function => (function.Key, function.Value)));
        Assert.Null(numbers.StackTraces);
    }

    [Fact]
    public void WhatAnInstantiationWasGivenIsFoundByItsOwnName()
    {
        var ledger = new PatchLedger(500, 900, 12, 40, 90)
        {
            StaticFields = [new(Field, "Each<int>::One", 440, 4, [])],
            Functions = [new(new(SymbolNumberingFixtures.Generic, "Each<int>::.cctor"), 38)],
            Initializers = [new(new(SymbolNumberingFixtures.Generic, "Each<int>::.cctor"), 38, 37, 476)],
        };

        var numbers = Read(ledger, new());

        Assert.Equal([(new(StaticDataKind.ConstructedStaticField, "Each<int>::One"), new(440, 4)), (new(StaticDataKind.StaticInitializerGuard, "Each<int>::.cctor"), new(476, 4))],
            numbers.StaticData.OrderBy(static piece => piece.Value.Address).Select(static piece => (piece.Key, piece.Value)));
        Assert.Equal(37, numbers.Functions["static-initializer:Each<int>::.cctor"]);
    }

    [Fact]
    public void TheNamesOfAProgramWithStackTracesAreThoseItsSymbolsHave()
    {
        var symbols = new StackTraceNumbers(ImmutableDictionary<int, string>.Empty.Add(1, "before"),
            ImmutableDictionary<EntityKey, int>.Empty.Add(SymbolNumberingFixtures.A, 1), [], []);

        var numbers = Read(new(500, 900, 12, 40, 90), new() { StackTraces = symbols }, new WasmStackTraceSymbol(1, "A")).StackTraces!;

        Assert.Equal("A", Assert.Single(numbers.Names).Value);
        Assert.Same(symbols.Methods, numbers.Methods);
    }

    // A method no trace shows has no symbol.
    [Fact]
    public void TheSymbolsOfTheMethodsEditsWroteJoinThem()
    {
        var lines = new EditedMethodSymbols(1, [new(0, 6)], [5], []);
        var ledger = new PatchLedger(500, 900, 12, 40, 90)
        {
            Symbols = new(9, [lines])
            {
                Appended = [new(new(SymbolNumberingFixtures.New), 7), new(new(SymbolNumberingFixtures.Generic, "G<int>"), 8),
                    new(new(SymbolNumberingFixtures.Hidden), null), new(new(SymbolNumberingFixtures.Hidden, "H<int>"), null)],
            },
        };

        var numbers = Read(ledger, new() { StackTraces = new([], ImmutableDictionary<EntityKey, int>.Empty.Add(SymbolNumberingFixtures.A, 1), [], []) },
            new WasmStackTraceSymbol(1, "A")).StackTraces!;

        Assert.Equal([(SymbolNumberingFixtures.A, 1), (SymbolNumberingFixtures.New, 7)],
            numbers.Methods.OrderBy(static method => method.Value).Select(static method => (method.Key, method.Value)));
        Assert.Equal(("G<int>", 8), Assert.Single(numbers.Instances) is var instance ? (instance.Key, instance.Value) : default);
        Assert.Same(lines, numbers.Lines[1]);
    }

    [Fact]
    public void NeedsItsCollaboratorsAndInputs()
    {
        var kept = SymbolNumberingFixtures.Kept(null, new(500, 900, 12, 40, 90));
        var (metadata, types) = (EmissionFixtures.Snapshot, EmissionFixtures.Fake<ITypeIdentityResolver>(static (_, _) => null));

        Assert.Throws<ArgumentNullException>("sidecars", () => new RunningNumbersReader(null!, new ManagedMethodIdentityFactory()));
        Assert.Throws<ArgumentNullException>("identities", () => new RunningNumbersReader(new SymbolSidecarReader(), null!));
        Assert.Throws<ArgumentNullException>("kept", () => Reader().Read(null!, metadata, types));
        Assert.Throws<ArgumentNullException>("metadata", () => Reader().Read(kept, null!, types));
        Assert.Throws<ArgumentNullException>("types", () => Reader().Read(kept, metadata, null!));
    }

    // Its function has no name any more, and its index is not given out again.
    [Fact]
    public void AnAddedMethodThatIsGoneHasNoNumber()
    {
        var gone = SymbolNumberingFixtures.New with { MetadataToken = 0x0600000B };
        var ledger = new PatchLedger(500, 900, 12, 41, 90)
        {
            Functions = [new(new(gone), 38), new(new(gone, "gone<int>"), 39), new(new(SymbolNumberingFixtures.New), 40)],
        };

        var numbers = Read(ledger, new() { NextFunction = 38 });

        Assert.Equal(("method:New", 40), Assert.Single(numbers.Functions) is var function ? (function.Key, function.Value) : default);
        Assert.Equal(41, numbers.NextFunction);
    }

    private static MethodDefinitionModel Method(EntityKey key, string name) =>
        new(key, new(key.Assembly, 0x02000001), name, true, MethodSignatureModel.Create(CliValueKind.Void), 0);

    private static RunningNumbersReader Reader() => new(new SymbolSidecarReader(),
        EmissionFixtures.Fake<IManagedMethodIdentityFactory>(static (_, arguments) => new ManagedMethodIdentity(((MethodDefinitionModel)arguments[0]!).Name)));

    private static ProgramNumbers Read(PatchLedger ledger, ProgramNumbers numbers, params WasmStackTraceSymbol[] symbols)
    {
        var kept = SymbolNumberingFixtures.Kept(null, ledger);
        using var units = kept.Units;
        return Reader().Read(kept with
        {
            Facts = kept.Facts with { MethodSymbols = SymbolNumberingFixtures.Sidecar([.. symbols]) },
            Plans = kept.Plans with { Numbers = numbers },
        }, EmissionFixtures.Snapshot with { Methods = [Method(SymbolNumberingFixtures.A, "A"), Method(SymbolNumberingFixtures.New, "New"), Method(SymbolNumberingFixtures.Generic, "G")] },
            EmissionFixtures.Fake<ITypeIdentityResolver>(static (_, _) => null));
    }
}
