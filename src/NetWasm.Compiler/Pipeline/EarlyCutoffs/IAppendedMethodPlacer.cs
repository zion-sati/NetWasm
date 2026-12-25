// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAppendedMethodPlacer
{
    // The last compile as one that already had the methods an edit adds: each with its function's index, its name and
    // what its callers may assume of it. One an earlier edit added keeps its index.
    CutoffFinding<KeptCompilation> Place(KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata);
}
