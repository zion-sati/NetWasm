// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads the program the last compile kept, whose bodies are read again only where something asks for them.</summary>
internal interface IKeptProgramOpener
{
    // Null where none was kept, or not one this compiler can read.
    ReachableProgram? Open(EarlyCutoffRequest request, KeptCompilation kept, ProgramMetadataServices metadata);
}
