// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

// Follows the address back to the instruction that made it, not the type it is declared with: a pointer, a call or
// Unsafe.As gives an address of any type.
internal sealed class OwnVariablePartReader(IAccessedFieldReader fields, IPartAccessDecider parts, IArgumentTypeReader argumentTypes)
    : IOwnVariablePartReader
{
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IPartAccessDecider _parts = parts ?? throw new ArgumentNullException(nameof(parts));
    private readonly IArgumentTypeReader _argumentTypes = argumentTypes ?? throw new ArgumentNullException(nameof(argumentTypes));

    public CliTypeIdentity? Read(AddressedCode code, int index, int slot)
    {
        ArgumentNullException.ThrowIfNull(code);
        return Made(code, code.First + index, slot);
    }

    private CliTypeIdentity? Made(AddressedCode code, int taker, int slot)
    {
        if (code.Producers.Find(taker, slot) is not { } maker) return null;
        var instruction = code.Body.Instructions[maker];
        return instruction switch
        {
            { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } => code.Body.LocalSignatureTypes[local],
            { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var argument } } =>
                _argumentTypes.Read(code.Of.Callee, argument),
            { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 0 } } when code.Of.Constructed && !Replaces(code.Body) =>
                code.Of.Callee.DeclaringType,
            { Operation: CilOperation.LoadFieldAddress } => Made(code, maker, slot) is { } container && _parts.StaysWithin(instruction, 0, container)
                ? _fields.Read(instruction).Type
                : null,
            _ => null,
        };
    }

    // Whether a constructor may give its receiver's argument another address than its new object's.
    private static bool Replaces(CilMethodBody body) => body.Instructions.Any(static instruction => instruction is
    {
        Operation: CilOperation.StoreArgument or CilOperation.LoadArgumentAddress,
        Operand: CilOperand.Index { Value: 0 },
    });
}
