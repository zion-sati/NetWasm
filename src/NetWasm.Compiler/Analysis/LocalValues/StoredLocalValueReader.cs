// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

// `x = 5`, `x = y`, `x = y + 5` and `x = y - 5`. A store into anything smaller than an int may cut the value off, so there
// only a local of the same type gives it.
internal sealed class StoredLocalValueReader(ISumSignReader sums) : IStoredLocalValueReader
{
    private readonly ISumSignReader _sums = sums ?? throw new ArgumentNullException(nameof(sums));

    public StoredLocalValue? Read(LocalMethod method, ImmutableArray<CilInstruction> code, int index)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = method.Body;
        if (index == 0 || code[index].Operand is not CilOperand.Index { Value: var stored } || method.Hidden.Contains(stored)) return null;
        if (Local(code[index - 1]) is { } copied)
        {
            return !method.Hidden.Contains(copied) && body.LocalSignatureTypes[copied] == body.LocalSignatureTypes[stored] ? new(copied, 0, index - 1) : null;
        }
        if (!method.Ints.Contains(stored)) return null;
        if (Constant(code[index - 1]) is { } constant) return new(null, constant, index - 1);
        return index >= 3 && _sums.Read(code[index - 1].Operation) is { } sign &&
            Constant(code[index - 2]) is { } added && Local(code[index - 3]) is { } source && method.Ints.Contains(source)
            ? new(source, unchecked(sign * added), index - 3)
            : null;
    }

    private static int? Local(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } ? local : null;

    private static int? Constant(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } } ? value : null;
}
