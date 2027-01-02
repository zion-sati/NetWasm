// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IAddressedTypeReader
{
    // The type of the value in the place whose address the instruction loads; null when it loads none, or when the method
    // doesn't show the type.
    CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction);
}

internal sealed class AddressedTypeReader(IFieldRepository fields, ISlotDeclaredTypeReader slots) : IAddressedTypeReader
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ISlotDeclaredTypeReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadFieldAddress or CilOperation.LoadStaticFieldAddress } =>
            FieldOperand.Describe(instruction.Operand, _fields)?.Type,
        { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } => _slots.Read(body, (false, local)),
        { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var argument } } => _slots.Read(body, (true, argument)),
        { Operation: CilOperation.LoadArrayElementAddress, Operand: CilOperand.TypeIdentity { Value: var element } } => element,
        // The decoder gives a rectangular array's operations its array type.
        { Operation: CilOperation.LoadRectangularArrayElementAddress, Operand: CilOperand.TypeIdentity { Value: var array } } => array.ElementType,
        _ => null,
    };
}
