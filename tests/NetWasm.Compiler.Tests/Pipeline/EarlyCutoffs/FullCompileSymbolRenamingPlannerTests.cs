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

// The kept sidecars are named again, under a build ID taken again, only where a name changed.
public sealed class FullCompileSymbolRenamingPlannerTests
{
    private static readonly string Before = new('a', SymbolSidecarWriter.BuildIdLength);
    private static readonly string After = new('b', SymbolSidecarWriter.BuildIdLength);
    private static readonly ImmutableArray<WasmStackTraceSymbol> Kept = [new(1, "M in a.cs:line 3")];
    private static readonly ImmutableArray<WasmStackTraceSymbol> Moved = [new(1, "M in a.cs:line 4")];

    [Fact]
    public void TheSameNamesKeepTheFactsAndTheBuildId()
    {
        var facts = Facts();

        Assert.Equal(new(facts, null), Plan(facts, Kept));
    }

    [Fact]
    public void AMovedLineTakesTheBuildIdAgainInBothSidecars()
    {
        var facts = Facts();

        var renaming = Plan(facts, Moved);

        Assert.NotNull(renaming);
        Assert.Equal(Encoding.Unicode.GetBytes(Before), renaming.BuildId!.From);
        Assert.Equal(Encoding.Unicode.GetBytes(After), renaming.BuildId.To);
        Assert.Equal(Sidecar(SymbolSidecarKind.Method, After, Moved), renaming.Facts.MethodSymbols);
        Assert.Equal(Sidecar(SymbolSidecarKind.Type, After, Kept), renaming.Facts.TypeSymbols);
        Assert.Equal(Sidecar(SymbolSidecarKind.Type, Before, Kept), facts.TypeSymbols);
    }

    [Fact]
    public void WithoutTheDigestOrASidecarAMovedLineCannotBeNamed()
    {
        Assert.Null(Plan(Facts() with { TypeSymbolsDigest = null }, Moved));
        Assert.Null(Plan(Facts() with { MethodSymbols = null }, Kept));
        Assert.Null(Plan(Facts() with { MethodSymbols = [1] }, Kept));
        Assert.Null(Plan(Facts() with { TypeSymbols = null }, Kept));
        Assert.Null(Plan(Facts() with { TypeSymbols = [1] }, Kept));
    }

    private static SymbolRenaming? Plan(KeptCompilationFacts facts, ImmutableArray<WasmStackTraceSymbol> symbols) =>
        new FullCompileSymbolRenamingPlanner(new BuildIds(), new SymbolSidecarWriter()).Plan(facts,
            new(ImmutableDictionary<TracedMethod, UnitLookup<ImmutableArray<StackTraceLocationSymbol>>>.Empty) { Symbols = symbols });

    private static KeptCompilationFacts Facts() => new("options", 0, null!, [], [], null, false,
        Sidecar(SymbolSidecarKind.Type, Before, Kept), Sidecar(SymbolSidecarKind.Method, Before, Kept))
    { TypeSymbolsDigest = [3, 4] };

    private static byte[] Sidecar(SymbolSidecarKind kind, string buildId, ImmutableArray<WasmStackTraceSymbol> symbols) =>
        new SymbolSidecarWriter().Write(kind, buildId, [.. symbols.Select(symbol => new SymbolSidecarEntry(symbol.Id,
            kind == SymbolSidecarKind.Type ? [symbol.Name, null, null, null] : [symbol.Name]))]).Bytes;

    private sealed class BuildIds : ISymbolBuildIdCalculator
    {
        public string Calculate(ImmutableArray<byte> typeSymbolsDigest, ImmutableArray<WasmStackTraceSymbol> methodSymbols)
        {
            Assert.Equal([3, 4], typeSymbolsDigest);
            Assert.Equal(Moved, methodSymbols);
            return After;
        }
    }
}
