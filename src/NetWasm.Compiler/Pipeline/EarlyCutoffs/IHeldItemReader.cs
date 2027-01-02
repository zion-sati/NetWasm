// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IHeldItemReader
{
    // The items an edited method adds under names of its own whose needs the last full compile's program meets already.
    IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, UnitProgramFacts program,
        ProgramMetadataServices metadata);
}
