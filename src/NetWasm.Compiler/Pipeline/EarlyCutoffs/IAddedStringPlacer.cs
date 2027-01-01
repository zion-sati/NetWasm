// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAddedStringPlacer
{
    // Lays out the literals that the last compile has no answer for.
    CutoffFinding<EditedStrings> Place(IEnumerable<string> values, PatchLedger ledger, UnitAnswers last, WasmTarget target);
}
