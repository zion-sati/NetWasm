// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IMissingInitializerFinder
{
    // The static constructors of the types these name that the running program does not have.
    ImmutableArray<WrittenMethod> Find(EditedMethods methods, KeptCompilation kept, MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata);
}
