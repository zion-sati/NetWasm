// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Finds a method an edit writes that can make an object of a struct that edits added, or compares or hashes one by its fields.</summary>
internal interface IAddedStructObstacleFinder
{
    string? Find(EditedMethods analyzed, UnitProgramFacts program, ProgramMetadataServices metadata);
}
