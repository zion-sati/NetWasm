// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAppendableStaticFieldReader
{
    // The static fields a method reads, writes or takes the address of that need nothing but storage where the program has none.
    IEnumerable<FieldDefinitionModel> Read(ReachableMethodAnalysis analysis, UnitProgramFacts program, ProgramMetadataServices metadata);
}
