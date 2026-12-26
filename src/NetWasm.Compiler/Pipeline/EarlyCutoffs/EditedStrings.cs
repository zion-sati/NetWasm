// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The literals of the edited methods that the last full compile laid out nowhere: where each is, the data of the ones
// this edit adds, and the ledger with them.
internal sealed record EditedStrings(ImmutableDictionary<string, StringLayout> Layouts, ImmutableArray<DataSegment> Added, PatchLedger? Ledger)
{
    public static EditedStrings None(PatchLedger? ledger) => new(ImmutableDictionary<string, StringLayout>.Empty, [], ledger);
}
