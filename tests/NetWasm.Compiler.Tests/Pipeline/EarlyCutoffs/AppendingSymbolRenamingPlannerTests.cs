// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendingSymbolRenamingPlannerTests
{
    private static readonly string Before = new('a', SymbolSidecarWriter.BuildIdLength);
    private static readonly string After = new('b', SymbolSidecarWriter.BuildIdLength);
    private static readonly ImmutableArray<WasmStackTraceSymbol> Renamed = [new(2, "M in a.cs:line 4"), new(3, "N")];
    private static readonly KeptCompilationFacts Facts = new("options", 0, null!, [], [], null, false,
        Sidecar(SymbolSidecarKind.Type, Before, new WasmStackTraceSymbol(1, "T")), Sidecar(SymbolSidecarKind.Method, Before, new(1, "M"), new(2, "M in a.cs:line 3")));

    [Fact]
    public void AnEditThatChangesNoNameKeepsTheBuildId() => Assert.Equal(new(Facts, null), Plan(Facts, []));

    // The build ID follows from the last one, so the same names after another build have another.
    [Fact]
    public void ChangedNamesTakeTheBuildIdAgainInBothSidecars()
    {
        var renaming = Plan(Facts, Renamed)!;

        Assert.Equal((Before, After), (Encoding.Unicode.GetString(renaming.BuildId!.From), Encoding.Unicode.GetString(renaming.BuildId.To)));
        Assert.Equal(Sidecar(SymbolSidecarKind.Type, After, new WasmStackTraceSymbol(1, "T")), renaming.Facts.TypeSymbols);
        Assert.Equal(After, new SymbolSidecarView(renaming.Facts.MethodSymbols!).BuildId);
        Assert.Equal([new(1, "M"), .. Renamed], new SymbolSidecarReader().Read(renaming.Facts.MethodSymbols!));
    }

    [Fact]
    public void WithoutASidecarNothingCanBeNamed()
    {
        Assert.Null(Plan(Facts with { MethodSymbols = null }, Renamed));
        Assert.Null(Plan(Facts with { MethodSymbols = [1] }, []));
        Assert.Null(Plan(Facts with { TypeSymbols = null }, Renamed));
        Assert.Null(Plan(Facts with { TypeSymbols = [1] }, []));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("buildIds", () => new AppendingSymbolRenamingPlanner(null!, Editor));
        Assert.Throws<ArgumentNullException>("sidecars", () => new AppendingSymbolRenamingPlanner(new BuildIds(), null!));
        Assert.Throws<ArgumentNullException>("facts", () => Plan(null!, []));
        Assert.Throws<ArgumentNullException>("stackTraces", () => new AppendingSymbolRenamingPlanner(new BuildIds(), Editor).Plan(Facts, null!));
    }

    private static SymbolSidecarEditor Editor => new(new SymbolSidecarReader(), new SymbolSidecarWriter());

    private static SymbolRenaming? Plan(KeptCompilationFacts facts, ImmutableArray<WasmStackTraceSymbol> renamed) =>
        new AppendingSymbolRenamingPlanner(new BuildIds(), Editor).Plan(facts,
            new(ImmutableDictionary<TracedMethod, UnitLookup<ImmutableArray<StackTraceLocationSymbol>>>.Empty) { Renamed = renamed });

    private static byte[] Sidecar(SymbolSidecarKind kind, string buildId, params WasmStackTraceSymbol[] symbols) =>
        new SymbolSidecarWriter().Write(kind, buildId, [.. symbols.Select(symbol => new SymbolSidecarEntry(symbol.Id,
            kind == SymbolSidecarKind.Type ? [symbol.Name, null, null, null] : [symbol.Name]))]).Bytes;

    private sealed class BuildIds : ISymbolBuildIdCalculator
    {
        public string Calculate(ImmutableArray<byte> typeSymbolsDigest, ImmutableArray<WasmStackTraceSymbol> methodSymbols)
        {
            Assert.Equal(Encoding.Unicode.GetBytes(Before), typeSymbolsDigest);
            Assert.Equal(Renamed, methodSymbols);
            return After;
        }
    }
}
