// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal sealed class PushedArrayTypeReader(IDeclaredArrayTypeReader declared, IReturnedArrayTypeReader returned) : IPushedArrayTypeReader
{
    private readonly IDeclaredArrayTypeReader _declared = declared ?? throw new ArgumentNullException(nameof(declared));
    private readonly IReturnedArrayTypeReader _returned = returned ?? throw new ArgumentNullException(nameof(returned));

    public CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction, IReadOnlyDictionary<int, CliTypeIdentity> arrayLocals) =>
        ClosedSzArray.Of(instruction switch
        {
            { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }
                when arrayLocals.TryGetValue(local, out var stored) => stored,
            { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }
                when (uint)local < (uint)body.LocalSignatureTypes.Length => body.LocalSignatureTypes[local],
            { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } =>
                method.Signature.ReturnSignatureType.Shape == CliTypeShape.SzArray
                    ? method.Signature.ReturnSignatureType
                    : _returned.Read(method),
            { Operation: CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value: var method } } =>
                method.Signature.ReturnSignatureType,
            _ => _declared.Read(instruction),
        });
}
