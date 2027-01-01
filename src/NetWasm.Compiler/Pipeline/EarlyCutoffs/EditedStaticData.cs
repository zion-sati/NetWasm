// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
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
    // The types of the fields of constants, by their names, where no code asked for one before.
    public ImmutableDictionary<string, ValueLayout> ConstantTypes { get; init; } = ImmutableDictionary<string, ValueLayout>.Empty;

    // The Type objects that the program has and no code named before, by their types' names.
    public ImmutableDictionary<string, ProgramNumber> TypeObjects { get; init; } = ImmutableDictionary<string, ProgramNumber>.Empty;

    public static EditedStaticData None { get; } =
        new(ImmutableDictionary<string, StringLayout>.Empty, ImmutableDictionary<(UnitQueryKind, string), StaticFieldLayout>.Empty, [], null);
}
