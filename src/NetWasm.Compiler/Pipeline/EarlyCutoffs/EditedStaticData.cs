// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The literals and static fields the edited methods are the first to name: where each is, the data this edit adds for
// them, and the ledger with them; none without a ledger.
internal sealed record EditedStaticData(
    ImmutableDictionary<string, StringLayout> Strings,
    ImmutableDictionary<(UnitQueryKind Kind, string Key), StaticFieldLayout> Fields,
    ImmutableArray<DataSegment> Added,
    PatchLedger? Ledger)
{
    public static EditedStaticData None { get; } =
        new(ImmutableDictionary<string, StringLayout>.Empty, ImmutableDictionary<(UnitQueryKind, string), StaticFieldLayout>.Empty, [], null);
}
