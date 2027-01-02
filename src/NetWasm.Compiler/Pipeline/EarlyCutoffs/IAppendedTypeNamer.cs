// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAppendedTypeNamer
{
    // The names of types that are no instantiations, as a full compile writes them for the running program.
    ImmutableArray<RuntimeTypeSymbol> Name(ImmutableArray<AddedType> types, MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata);
}
