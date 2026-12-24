// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IFoldedReadObstacleFinder
{
    // The edited read of a field a full compile folds, by the writes the last compile recorded, or null when there is none.
    string? Find(EditedMethods analyzed, UnitFieldWrites? writes, ProgramMetadataServices metadata);
}
