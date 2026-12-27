// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class SymbolNumbererSelectorTests
{
    private readonly FullCompileSymbolNumberer _full = new(SymbolNumberingFixtures.Debugged(ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty));
    private readonly AppendingSymbolNumberer _appending = new(
        SymbolNumberingFixtures.Debugged(ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty), new ChangedSymbolNamesFactory(), new EditedSymbolPlanner(), new MovedLineNamer(), new StackTraceMethodClassifier());

    // Only a build with room for edits goes on from its own symbols.
    [Fact]
    public void ABuildWithALedgerAppends()
    {
        var selector = new SymbolNumbererSelector(_full, _appending);

        Assert.Same(_full, selector.Select(null));
        Assert.Same(_appending, selector.Select(new(0, 0, 1, 0, 0)));
    }

    [Fact]
    public void NeedsBoth()
    {
        Assert.Throws<ArgumentNullException>("full", () => new SymbolNumbererSelector(null!, _appending));
        Assert.Throws<ArgumentNullException>("appending", () => new SymbolNumbererSelector(_full, null!));
    }
}
