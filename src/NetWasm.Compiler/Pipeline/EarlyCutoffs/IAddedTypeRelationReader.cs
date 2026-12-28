// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAddedTypeRelationReader
{
    // The added types with the interfaces of the program that each converts to.
    CutoffFinding<AddedType[]> Read(ImmutableArray<AddedType> types, KeptCompilation kept, EarlyCutoffRequest request,
        ProgramMetadataServices metadata);
}
