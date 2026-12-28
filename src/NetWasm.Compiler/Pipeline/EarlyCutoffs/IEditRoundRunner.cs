// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditRoundRunner
{
    // Analyzes the methods against the types the program makes objects of, and every method that they need and it lacks.
    CutoffFinding<EditRounds> Run(ImmutableArray<WrittenMethod> first, EditedProgram program, EditedMethodAnalysis analysis, EarlyCutoffRequest request,
        KeptCompilation kept, ProgramMetadataServices metadata);
}
