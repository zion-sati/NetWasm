// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IRemovedTypeNumberReader
{
    // The numbers of the running program's types that no name finds any more: those that are gone, and what is made of them.
    IReadOnlySet<int> Read(MetadataCompilationSnapshot metadata, UnitProgramFacts program, ProgramNumbers numbers);
}
