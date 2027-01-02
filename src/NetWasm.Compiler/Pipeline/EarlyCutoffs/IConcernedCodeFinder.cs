// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IConcernedCodeFinder
{
    // What of the program's code needs a case for a type of these or another one for an override, or why that cannot be written again.
    CutoffFinding<ConcernedCode> Find(ImmutableArray<UnitTypeCases> cases, IReadOnlyCollection<CliTypeIdentity> added, ChangedOverrides overrides, IAnsweredDeclarationFinder answered,
        EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
