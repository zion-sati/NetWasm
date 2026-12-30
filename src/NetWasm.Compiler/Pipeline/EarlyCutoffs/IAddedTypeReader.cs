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
    // The types that the methods name and those that the program has with each of them, as far as it has no number for them yet: a
    // full compile's own closure. Each comes after its base types; those that are no instantiation come first, by assembly and token.
    ImmutableArray<CliTypeIdentity> Read(IEnumerable<ReachableMethodAnalysis> methods, ProgramNumbers numbers, EarlyCutoffRequest request,
        ProgramMetadataServices metadata);
}
