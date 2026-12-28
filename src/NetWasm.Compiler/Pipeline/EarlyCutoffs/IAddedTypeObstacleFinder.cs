// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAddedTypeObstacleFinder
{
    // Why a type the program lacks changes more of it than what names the type, or null where it does not.
    string? Find(TypeDefinitionModel type, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
