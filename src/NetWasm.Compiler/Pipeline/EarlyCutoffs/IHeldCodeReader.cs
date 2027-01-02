// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IHeldCodeReader
{
    // The methods of the cases, each once, to compile them again, or why one cannot be. Those that an edit took away are left out.
    CutoffFinding<WrittenMethod[]> Read(IEnumerable<UnitTypeCases> cases, IRemovedTypeFinder removed, MetadataCompilationSnapshot program, ProgramMetadataServices metadata);
}
