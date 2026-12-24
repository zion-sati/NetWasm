// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal sealed class SlotArrayElementTypeReader(ISlotDeclaredTypeReader slots) : ISlotArrayElementTypeReader
{
    private readonly ISlotDeclaredTypeReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public CliTypeIdentity? Read(CilMethodBody body, CilInstruction load)
    {
        ArgumentNullException.ThrowIfNull(load);
        var type = load switch
        {
            { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } => _slots.Read(body, (false, local)),
            { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => _slots.Read(body, (true, argument)),
            _ => null,
        };
        while (type is { Shape: CliTypeShape.Modified, ElementType: { } unmodified }) type = unmodified;
        return type is
        {
            Shape: CliTypeShape.SzArray,
            ElementType:
            {
                ContainsGenericParameters: false,
                Shape: not (CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer),
            } element,
        }
            ? element
            : null;
    }
}
