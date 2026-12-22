// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;

internal interface IManagedAggregateOutgoingKindReader
{
    // The stack kinds after the block's instruction: those the next instruction, the exit's or the block it falls
    // through to starts with.
    ImmutableArray<CliValueKind> Read(StructuredMethod method, StructuredBlockDefinition block, int instructionIndex);
}
