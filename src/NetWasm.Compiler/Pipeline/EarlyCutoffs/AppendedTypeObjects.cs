// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The running program's edits with the types one more adds, the objects themselves, and all runs of Type objects that edits added.
/// </summary>
internal sealed record AppendedTypeObjects(PatchLedger Ledger, ImmutableArray<AppendedType> Added, ImmutableArray<DataSegment> Data,
    ImmutableArray<TypeObjectRun> Runs);
