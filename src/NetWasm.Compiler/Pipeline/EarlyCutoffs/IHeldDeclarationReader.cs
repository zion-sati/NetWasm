// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IHeldDeclarationReader
{
    // The declaration the last compile held, or why this one cannot have it.
    CutoffFinding<MethodInstanceModel> Read(UnitDeclaration held, IRemovedTypeFinder removed, MetadataCompilationSnapshot program, ProgramMetadataServices metadata);
}
