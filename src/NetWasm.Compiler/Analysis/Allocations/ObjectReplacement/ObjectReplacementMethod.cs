// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// A body whose objects are being replaced, with the facts every step reads: the offsets control reaches other than by
// falling through, the graph, what is on the stack at each instruction and what pushed it, whether each instruction
// lies in a handler or a filter, and each offset's instruction.
internal sealed record ObjectReplacementMethod(
    CilMethodBody Body,
    IReadOnlySet<int> Entries,
    ControlFlowGraph Graph,
    IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> EntryStacks,
    StackSlotProducers Producers,
    bool[] InHandler,
    IReadOnlyDictionary<int, int> Indices);
