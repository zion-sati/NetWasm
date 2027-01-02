// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAddedTypeLayouter
{
    // The layouts of types the program lacks, numbered from the given number on.
    CutoffFinding<AddedTypeLayouts> Layout(ImmutableArray<CliTypeIdentity> types, int firstTypeId, WasmTarget target, UnitAnswers last,
        MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata);
}
