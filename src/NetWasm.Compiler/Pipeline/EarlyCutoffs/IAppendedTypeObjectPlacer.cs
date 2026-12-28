// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// Gives types an edit adds their Type objects, past the static data of the running program. Every type of a hot-reload build has
/// one: the runtime would otherwise make its own at the first GetType, and typeof would then name another object.
/// </summary>
internal interface IAppendedTypeObjectPlacer
{
    CutoffFinding<AppendedTypeObjects> Place(ImmutableArray<AppendedType> added, PatchLedger ledger, UnitAnswers last,
        MetadataCompilationSnapshot metadata, WasmTarget target);
}
