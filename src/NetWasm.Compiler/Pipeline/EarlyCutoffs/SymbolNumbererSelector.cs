// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// An ordinary build's module is the one a full compile writes, so its symbols are too. A hot-reload build's may go on from
// the last compile's.
internal sealed class SymbolNumbererSelector(ISymbolNumberer full, ISymbolNumberer appending) : ISymbolNumbererSelector
{
    private readonly ISymbolNumberer _full = full ?? throw new ArgumentNullException(nameof(full));
    private readonly ISymbolNumberer _appending = appending ?? throw new ArgumentNullException(nameof(appending));

    public ISymbolNumberer Select(PatchLedger? ledger) => ledger is null ? _full : _appending;
}
