// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class StoredValueReader(IMethodRepository methods, ISlotDeclaredTypeReader slots) : IStoredValueReader
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ISlotDeclaredTypeReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public void Read(CilMethodBody body, CilInstruction instruction, List<StoredValue> stored)
    {
        switch (instruction.Operation)
        {
            case CilOperation.StoreLocal:
                stored.Add(new(1, body.LocalSignatureTypes[((CilOperand.Index)instruction.Operand).Value]));
                break;
            case CilOperation.StoreArgument when _slots.Read(body, (true, ((CilOperand.Index)instruction.Operand).Value)) is { } argument:
                stored.Add(new(1, argument));
                break;
            case CilOperation.Return when DeclaredTypes.Signature(body) is { ReturnType: not CliValueKind.Void } signature:
                stored.Add(new(1, signature.ReturnSignatureType));
                break;
            case CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject or CilOperation.CallIndirect:
                var parameters = (instruction.Operand is CilOperand.CallSite site ? site.Signature : DeclaredTypes.Called(instruction, _methods))
                    .ParameterSignatureTypes;
                var above = instruction.Operation == CilOperation.CallIndirect ? 1 : 0;
                for (var parameter = 0; parameter < parameters.Length; parameter++)
                {
                    stored.Add(new(parameters.Length - parameter + above, parameters[parameter]));
                }
                break;
        }
    }
}
