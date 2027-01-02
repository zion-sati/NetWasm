// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAddedTypeRelationReader
{
    // What each added type converts to, and which types of the program convert to an added one.
    CutoffFinding<AddedTypeRelations> Read(ImmutableArray<AddedType> types, KeptCompilation kept, EarlyCutoffRequest request,
        ProgramMetadataServices metadata);
}
