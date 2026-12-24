// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedByRefEffectsReader
{
    // The edited methods' by-ref effects, or why they may differ from the last compile's.
    CutoffFinding<EditedByRefEffects> Read(EditedMethods analyzed, UnitProgramFacts program, ProgramMetadataServices metadata,
        IReplaceableMethodClassifier replaceable);
}
