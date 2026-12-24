// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The value stays on the stack from test to test, so branch folding, which reads one block's stack, sees no constant in a
// later test; the rules that fold or prune a switch read its chain as a whole.
internal sealed class LoweredSwitchTestReader : ILoweredSwitchTestReader
{
    public LoweredSwitchTest? Read(
        ImmutableArray<CilInstruction> instructions, int at, IReadOnlyDictionary<int, int> entries, bool first) =>
        at + 4 < instructions.Length &&
        instructions[at].Operation == CilOperation.Duplicate &&
        entries.GetValueOrDefault(instructions[at].Offset) == (first ? 0 : 1) &&
        instructions[at + 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } } &&
        instructions[at + 2] is { Operation: CilOperation.BranchIfNotEqual, Operand: CilOperand.BranchTarget { Offset: var next } } &&
        next == instructions[at + 4].NextOffset &&
        instructions[at + 3].Operation == CilOperation.Pop &&
        instructions[at + 4].Operation == CilOperation.Branch
            ? new(value)
            : null;
}
