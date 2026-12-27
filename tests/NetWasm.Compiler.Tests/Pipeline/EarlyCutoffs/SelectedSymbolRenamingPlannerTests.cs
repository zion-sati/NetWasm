// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class SelectedSymbolRenamingPlannerTests
{
    private static readonly EarlyCutoffStackTraces StackTraces = new(ImmutableDictionary<TracedMethod, UnitLookup<ImmutableArray<StackTraceLocationSymbol>>>.Empty);
    private readonly Planner _full = new(), _appending = new();

    [Fact]
    public void TheSymbolsAreNamedAsTheyWereNumbered()
    {
        var planner = new SelectedSymbolRenamingPlanner(_full, _appending);

        Assert.Same(_full.Renaming, planner.Plan(null!, StackTraces));
        Assert.Same(_appending.Renaming, planner.Plan(null!, StackTraces with { Ledger = new PatchSymbolLedger(1, []) }));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("full", () => new SelectedSymbolRenamingPlanner(null!, _appending));
        Assert.Throws<ArgumentNullException>("appending", () => new SelectedSymbolRenamingPlanner(_full, null!));
        Assert.Throws<ArgumentNullException>("stackTraces", () => new SelectedSymbolRenamingPlanner(_full, _appending).Plan(null!, null!));
    }

    private sealed class Planner : ISymbolRenamingPlanner
    {
        public SymbolRenaming Renaming { get; } = new(null!, null);

        public SymbolRenaming? Plan(KeptCompilationFacts facts, EarlyCutoffStackTraces stackTraces) => Renaming;
    }
}
