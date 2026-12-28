// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// What the loops of one method are read with: its branches and loops, the handlers' instructions, the stack before each
// instruction by offset, the uses of its struct locals' addresses or of its objects (ILoopFieldOwnerFinder) by instruction,
// the uses of each of those locals after which something still holds an address of the struct or the object, where control
// goes back to from after each instruction (IEarliestReturnFinder), and by each of those locals the loops that find it there.
internal sealed record LoopFieldMethod(
    CilMethodBody Body,
    MethodBranchLayout Layout,
    IReadOnlyList<RoslynLoop> Loops,
    bool[] Handlers,
    StackDictionary Stacks,
    IReadOnlyDictionary<int, ImmutableArray<StructFieldUse>> Uses,
    IReadOnlyDictionary<int, ImmutableArray<int>> Kept,
    int[] EarliestReturns,
    IReadOnlyDictionary<int, ImmutableArray<RoslynLoop>> Owners);
