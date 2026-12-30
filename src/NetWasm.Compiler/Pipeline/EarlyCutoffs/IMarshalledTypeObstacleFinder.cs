// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Finds a type that an edited method names, and that the program can't tell Marshal's structure members about.</summary>
internal interface IMarshalledTypeObstacleFinder
{
    string? Find(EditedMethods analyzed, KeptCompilation kept, ProgramMetadataServices metadata);
}
