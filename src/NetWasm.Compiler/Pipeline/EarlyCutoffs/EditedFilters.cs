// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>The exception filters of the methods an edit wrote.</summary>
/// <param name="Numbers">The number of the filter that each clause has.</param>
/// <param name="Added">Those the running program doesn't have; null where it has them all.</param>
/// <param name="Ledger">What edits have added, with these.</param>
internal sealed record EditedFilters(IReadOnlyDictionary<ExceptionClauseKey, int> Numbers, AddedFilters? Added, PatchLedger? Ledger);
