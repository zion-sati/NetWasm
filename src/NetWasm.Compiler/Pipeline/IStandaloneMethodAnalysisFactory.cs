// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline;

/// <summary>Builds the analysis of single methods over a compile's metadata.</summary>
internal interface IStandaloneMethodAnalysisFactory
{
    StandaloneMethodAnalysis Create(MetadataCompilationSnapshot metadata, CompilationPreparation preparation);
}
