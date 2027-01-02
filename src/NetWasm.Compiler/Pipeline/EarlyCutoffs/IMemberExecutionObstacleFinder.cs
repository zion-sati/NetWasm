// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IMemberExecutionObstacleFinder
{
    // Why the program's code that runs a member for an expression tree lacks a case for one of the receivers or for an override, or null where it does not.
    string? Find(UnitPlans plans, ImmutableArray<CliTypeIdentity> receivers, ChangedOverrides overrides, IAnsweredDeclarationFinder answered, ProgramMetadataServices metadata);
}
