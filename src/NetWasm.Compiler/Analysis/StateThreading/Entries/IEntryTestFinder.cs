// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal interface IEntryTestFinder
{
    // The blocks that decide where a protected block goes on, from its first one: they only move values between locals and
    // the stack and branch, and nothing but the ones before leads to them. In the method's order.
    ImmutableArray<int> Find(ControlFlowGraph graph, CilExceptionRegion region);
}
