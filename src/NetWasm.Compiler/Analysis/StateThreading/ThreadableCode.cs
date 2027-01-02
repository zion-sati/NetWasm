// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

// What threading any state of a method needs to know of its code, whichever locals hold the state: the cases of its switches
// and the offsets of the stores that count.
internal sealed record ThreadableCode(ControlFlowGraph Graph, SwitchCases Cases, ImmutableHashSet<int> Counting);
