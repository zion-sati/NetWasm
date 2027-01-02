// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Finds an array of values that Array.CreateInstance can make once an edited method names a type, and that the program lacks.</summary>
internal interface ICreatedArrayObstacleFinder
{
    string? Find(EditedMethods analyzed, UnitProgramFacts program, EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
