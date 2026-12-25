// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IContributionObstacleFinder
{
    // Why the edited methods may not add to the program what they added in the last compile, or those an edit adds need
    // more than it has, or null.
    string? Find(WrittenMethods written, UnitProgramFacts program, CompilationInputObservation inputs, ProgramMetadataServices metadata);
}
