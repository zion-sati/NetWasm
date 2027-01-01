// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Finds an edited method that may take the answer to a query for attributes from what a field holds now.</summary>
internal interface IHeldTypeQueryObstacleFinder
{
    string? Find(EditedMethods analyzed, EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
