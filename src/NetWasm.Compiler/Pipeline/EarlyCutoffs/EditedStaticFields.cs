// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The static fields of the edited methods that the last full compile laid out nowhere: where each is, by what the code asks for it, the entries this
// edit adds to the table of those the collector reads, and the ledger with them.
internal sealed record EditedStaticFields(ImmutableDictionary<(UnitQueryKind Kind, string Key), StaticFieldLayout> Layouts, ImmutableArray<DataSegment> Added, PatchLedger Ledger)
{
    // The types of the fields of constants, by their names, where no code asked for one before.
    public ImmutableDictionary<string, ValueLayout> ConstantTypes { get; init; } = ImmutableDictionary<string, ValueLayout>.Empty;
}
