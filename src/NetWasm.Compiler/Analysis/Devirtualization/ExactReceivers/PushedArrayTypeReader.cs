// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

// The declared type is enough to close a call: the method an array's generic interface call reaches depends on the interface's
// type argument alone, so it is the same one for a string[] in an object[], or a uint[] in an int[].
internal sealed class PushedArrayTypeReader(
    IDeclaredArrayTypeReader declared,
    IReturnedArrayTypeReader returned,
    ISlotDeclaredTypeReader slots) : IPushedArrayTypeReader
{
    private readonly IDeclaredArrayTypeReader _declared = declared ?? throw new ArgumentNullException(nameof(declared));
    private readonly IReturnedArrayTypeReader _returned = returned ?? throw new ArgumentNullException(nameof(returned));
    private readonly ISlotDeclaredTypeReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction, IReadOnlyDictionary<int, CliTypeIdentity> arrayLocals) =>
        ClosedSzArray.Of(instruction switch
        {
            { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }
                when arrayLocals.TryGetValue(local, out var stored) => stored,
            { Operation: CilOperation.LoadLocal or CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var slot } } =>
                _slots.Read(body, (instruction.Operation == CilOperation.LoadArgument, slot)),
            { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } =>
                method.Signature.ReturnSignatureType.Shape == CliTypeShape.SzArray
                    ? method.Signature.ReturnSignatureType
                    : _returned.Read(method),
            { Operation: CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value: var method } } =>
                method.Signature.ReturnSignatureType,
            _ => _declared.Read(instruction),
        });
}
