// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAddedTypeReader
{
    // The definitions the methods name that the program has no number for, in the order of their assemblies' names and tokens, each
    // after its base types that the program lacks too.
    ImmutableArray<EntityKey> Read(IEnumerable<ReachableMethodAnalysis> methods, ProgramNumbers numbers, MetadataCompilationSnapshot snapshot,
        ProgramMetadataServices metadata);
}
