// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Ranges;

// One analysis of a method: its graph and slots, and the stacks asked for, filled as its blocks run.
internal sealed record RangeRunRequest(ValidatedControlFlowGraph ControlFlow, RangeSlotPlan Slots,
    IReadOnlyDictionary<int, int> BlocksByOffset, IReadOnlySet<int> Offsets,
    Dictionary<int, ImmutableArray<IntegerRange?>> Stacks);
