// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal sealed class AddressedVariableReader(ISlotDeclaredTypeReader slots) : IAddressedVariableReader
{
    private readonly ISlotDeclaredTypeReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public (int Index, CliTypeIdentity Type, CilOperation Load, CilOperation Store)? Read(CilMethodBody body, CilInstruction address)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(address);
        return address switch
        {
            { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } =>
                _slots.Read(body, (false, local)) is { } type ? (local, type, CilOperation.LoadLocal, CilOperation.StoreLocal) : null,
            { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var argument } } =>
                _slots.Read(body, (true, argument)) is { } type ? (argument, type, CilOperation.LoadArgument, CilOperation.StoreArgument) : null,
            _ => null,
        };
    }
}
