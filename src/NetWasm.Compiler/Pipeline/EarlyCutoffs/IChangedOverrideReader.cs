// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IChangedOverrideReader
{
    // What the edit changes, or why the program's calls of them cannot all be written again.
    CutoffFinding<ChangedOverrides> Read(EditedProgram program, EarlyCutoffRequest request, KeptCompilation kept, ProgramMetadataServices metadata);
}
