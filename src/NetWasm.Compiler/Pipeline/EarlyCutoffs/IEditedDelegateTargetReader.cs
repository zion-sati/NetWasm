// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedDelegateTargetReader
{
    // The methods a delegate of the running program may call that its last full compile did not list, those of earlier edits first.
    ImmutableArray<UnitMethodInstance> Read(EditedMethods analyzed, PatchLedger ledger, UnitProgramFacts program);
}
