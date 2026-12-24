// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

internal sealed class LookupAnswerWriter(MethodInstanceModel associatedPropertyGetter) : ILookupAnswerWriter
{
    private readonly MethodInstanceModel _associatedPropertyGetter = associatedPropertyGetter ??
        throw new ArgumentNullException(nameof(associatedPropertyGetter));

    // The answer: the receiver's Type object goes, then the member's descriptor, or null.
    public AttributeCilFragment Write(LookupMember? member)
    {
        var instructions = ImmutableArray.CreateBuilder<CilInstruction>();
        instructions.Add(new(0, 1, CilOperation.Pop, new CilOperand.None()));
        if (member is null)
        {
            instructions.Add(new(1, 2, CilOperation.LoadNull, new CilOperand.None()));
        }
        else
        {
            EmitMember(instructions, member);
        }
        return new(instructions.ToImmutable(), [], 2);
    }

    // The member's descriptor: the declaring type's handle selects the member's instantiation, as
    // GetMethodFromHandle(method, type) does; a property's is its accessor's descriptor asked for its property, as an
    // expression tree's property access reads it.
    private void EmitMember(ImmutableArray<CilInstruction>.Builder instructions, LookupMember member)
    {
        if (member.Field is { } field)
        {
            Emit(CilOperation.LoadFieldToken, new CilOperand.FieldInstance(field));
            Emit(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(member.Type));
            Emit(CilOperation.MaterializeField, new CilOperand.Index(2));
            return;
        }
        Emit(CilOperation.LoadMethodToken, new CilOperand.MethodInstance(member.Method!));
        Emit(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(member.Type));
        Emit(CilOperation.MaterializeMethod, new CilOperand.Index(2));
        if (member.IsProperty)
        {
            Emit(CilOperation.CallVirtual, new CilOperand.MethodInstance(_associatedPropertyGetter));
        }

        void Emit(CilOperation operation, CilOperand operand) =>
            instructions.Add(new(instructions.Count, instructions.Count + 1, operation, operand));
    }
}
