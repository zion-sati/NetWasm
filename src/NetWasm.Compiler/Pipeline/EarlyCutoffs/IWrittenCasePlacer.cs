// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IWrittenCasePlacer
{
    // The last compile as one that knows which of the methods an edit writes have cases for types: a later edit that adds a type writes them again.
    KeptCompilation Place(KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata);
}
