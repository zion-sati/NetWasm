// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldAccessors;

internal sealed class FieldAccessorReader(IFieldRepository fields) : IFieldAccessorReader
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public CilInstruction? Read(MethodInstanceModel method, CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        if (method.Definition.IsStatic || !body.ExceptionRegions.IsEmpty) return null;
        var operations = body.Instructions.Where(static candidate => candidate.Operation != CilOperation.Nop).ToArray();
        return Getter(method, operations) ?? Setter(method, operations);
    }

    private CilInstruction? Getter(MethodInstanceModel method, CilInstruction[] operations) =>
        method.Signature.ParameterSignatureTypes.IsEmpty && method.Signature.ReturnType != CliValueKind.Void &&
        operations is
        [
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 0 } },
        { Operation: CilOperation.LoadField } field,
        { Operation: CilOperation.Return },
        ] && method.Signature.ReturnSignatureType.Equals(OwnFieldType(method, field.Operand))
            ? field
            : null;

    private CilInstruction? Setter(MethodInstanceModel method, CilInstruction[] operations) =>
        method.Signature.ParameterSignatureTypes is [var parameter] && method.Signature.ReturnType == CliValueKind.Void &&
        operations is
        [
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 0 } },
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 1 } },
        { Operation: CilOperation.StoreField } field,
        { Operation: CilOperation.Return },
        ] && parameter.Equals(OwnFieldType(method, field.Operand))
            ? field
            : null;

    // The type of a field that an object of the method's type has; null for a static one and one of another type.
    private CliTypeIdentity? OwnFieldType(MethodInstanceModel method, CilOperand operand)
    {
        switch (operand)
        {
            case CilOperand.FieldInstance { Value: var instance }
                when !instance.Definition.IsStatic && instance.Definition.DeclaringType == method.Definition.DeclaringType &&
                    instance.DeclaringType.Equals(method.DeclaringType):
                return instance.FieldType;
            case CilOperand.Entity { Key: var key } when method.DeclaringType.Shape != CliTypeShape.GenericInstantiation:
                var field = _fields.GetField(key);
                return !field.IsStatic && field.DeclaringType == method.Definition.DeclaringType ? field.SignatureType : null;
            default:
                return null;
        }
    }
}
