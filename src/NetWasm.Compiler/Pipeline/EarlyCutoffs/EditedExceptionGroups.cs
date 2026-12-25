// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The exception groups of an edit's methods that are not the last full compile's: what each group's code is told of its
/// catch clauses, the clause tables this edit adds, and the ledger with them.
/// </summary>
internal sealed record EditedExceptionGroups(
    ImmutableArray<KeyValuePair<StructuredExceptionGroupKey, ExceptionGroupMetadata>> Groups,
    ImmutableArray<DataSegment> Added,
    PatchLedger? Ledger);
