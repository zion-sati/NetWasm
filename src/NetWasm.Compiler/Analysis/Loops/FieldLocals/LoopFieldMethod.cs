// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// What the loops of one method are read with: its branches, the handlers' instructions, the stack before each instruction
// by offset, the uses of its struct locals' addresses by instruction, the parts of each of those locals whose addresses
// something keeps, and where control goes back to from after each instruction (IEarliestReturnFinder).
internal sealed record LoopFieldMethod(
    CilMethodBody Body,
    MethodBranchLayout Layout,
    bool[] Handlers,
    StackDictionary Stacks,
    IReadOnlyDictionary<int, ImmutableArray<StructFieldUse>> Uses,
    IReadOnlyDictionary<int, ImmutableArray<int>> Kept,
    int[] EarliestReturns);
