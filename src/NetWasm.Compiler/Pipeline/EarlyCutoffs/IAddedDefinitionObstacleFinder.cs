// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAddedDefinitionObstacleFinder
{
    // Why a definition new to its assembly changes the program though nothing names it, or null when none does.
    string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
