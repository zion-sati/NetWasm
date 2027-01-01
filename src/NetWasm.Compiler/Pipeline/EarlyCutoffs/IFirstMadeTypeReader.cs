// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IFirstMadeTypeReader
{
    // The types that the program has, that none of its code makes an object of and that the methods do, in a fixed order. A struct whose
    // array they make counts, and one whose method they call as an interface's.
    ImmutableArray<CliTypeIdentity> Read(IEnumerable<ReachableMethodAnalysis> methods, UnitPlans plans, EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
