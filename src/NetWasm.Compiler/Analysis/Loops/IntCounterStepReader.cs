// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal sealed class IntCounterStepReader : IIntCounterStepReader
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity UInt32 = CliTypeIdentity.Primitive("u4", CliValueKind.I4);

    public int? Read(ReadOnlySpan<CilInstruction> code, ImmutableArray<CliTypeIdentity> locals) =>
        code is [var load, var one, var add, var store, ..] &&
        load is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var read } } &&
        one is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 1 } } &&
        add.Operation == CilOperation.Add &&
        store is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var written } } &&
        read == written && (locals[read] == Int32 || locals[read] == UInt32)
            ? read
            : null;
}
