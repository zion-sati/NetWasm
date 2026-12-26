// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.ValueSets;

// A method the flow reached, and which of its blocks can run.
internal sealed record ValueFlowMethod(ManagedMethodBody Body, ValueFlowSummary Summary, bool[] Runs);

// What one run of the flow found.
internal sealed record ValueFlowResult(ValueFlowGraph Graph, IReadOnlyCollection<ValueFlowMethod> Methods);
