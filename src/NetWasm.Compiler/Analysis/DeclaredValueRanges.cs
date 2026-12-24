// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IDeclaredValueRanges
{
    // The values the instruction's pushed value can take by its declared type, where that is a narrow integer type: a
    // local's, an argument's, a field's, a loaded or unboxed type's, or a called method's return type.
    IntegerRange? Of(CilMethodBody body, CilInstruction instruction);
}

// No declared types to read: each pushed value takes its stack kind's range.
internal sealed class NoDeclaredValueRanges : IDeclaredValueRanges
{
    public static readonly NoDeclaredValueRanges Instance = new();

    public IntegerRange? Of(CilMethodBody body, CilInstruction instruction) => null;
}

// A narrow local, argument or return holds only its type's values, as the stores, arguments and returns that may not
// fit are converted (NarrowingCoercionFinder), and memory of a narrow type holds only its bytes, extended as loaded.
internal sealed class DeclaredValueRanges(
    IMethodRepository methods, IFieldRepository fields, ITypeDefinitionResolver types, ISlotDeclaredTypeReader slots)
    : IDeclaredValueRanges
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ITypeDefinitionResolver _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ISlotDeclaredTypeReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public IntegerRange? Of(CilMethodBody body, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instruction);
        var type = instruction.Operation switch
        {
            CilOperation.LoadLocal => body.LocalSignatureTypes[((CilOperand.Index)instruction.Operand).Value],
            CilOperation.LoadArgument => _slots.Read(body, (true, ((CilOperand.Index)instruction.Operand).Value)),
            CilOperation.LoadField or CilOperation.LoadStaticField => instruction.Operand is CilOperand.FieldInstance field
                ? field.Value.FieldType
                : _fields.GetField(((CilOperand.Entity)instruction.Operand).Key).SignatureType,
            CilOperation.LoadObject or CilOperation.LoadArrayElement or CilOperation.UnboxAny =>
                ((CilOperand.TypeIdentity)instruction.Operand).Value,
            CilOperation.Call or CilOperation.CallVirtual => DeclaredTypes.Called(instruction, _methods).ReturnSignatureType,
            CilOperation.CallIndirect => ((CilOperand.CallSite)instruction.Operand).Signature.ReturnSignatureType,
            _ => null,
        };
        return type is null ? null : NarrowIntegerType.Of(type, _types)?.Range;
    }
}
