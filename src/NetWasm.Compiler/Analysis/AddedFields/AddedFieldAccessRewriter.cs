// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.AddedFields;

/// <summary>
/// Hot reload: a field an edit added to a class the running program has is in none of its objects. Each access becomes a call of
/// CoreLib's AddedFields, which keeps the values beside the objects, by the field's name in this program.
/// </summary>
internal sealed class AddedFieldAccessRewriter : IMethodRewriteRule
{
    private readonly IFieldRepository _fields;
    private readonly IAddedFieldAccessorResolver _accessors;
    private readonly IReplacedInstructionSplicer _splicer;

    public AddedFieldAccessRewriter(IFieldRepository fields, IAddedFieldAccessorResolver accessors, IReplacedInstructionSplicer splicer)
    {
        _fields = fields ?? throw new ArgumentNullException(nameof(fields));
        _accessors = accessors ?? throw new ArgumentNullException(nameof(accessors));
        _splicer = splicer ?? throw new ArgumentNullException(nameof(splicer));
    }

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        Dictionary<int, ImmutableArray<(CilOperation Operation, CilOperand Operand)>>? replaced = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            if (Field(instruction.Operand) is not ({ IsBesideObject: true } field, var type) ||
                _accessors.Resolve(instruction.Operation, type) is not { } accessor)
            {
                continue;
            }
            replaced ??= [];
            replaced.Add(index,
            [
                (CilOperation.LoadString, new CilOperand.UserString(field.BesideObjectName)),
                (CilOperation.Call, new CilOperand.MethodInstance(accessor)),
            ]);
            // A prefix, as volatile's, would now stand before the name.
            for (var prefix = index - 1; prefix >= 0 && body.Instructions[prefix].Operation is CilOperation.Volatile or CilOperation.Unaligned; prefix--)
                replaced.Add(prefix, [(CilOperation.Nop, new CilOperand.None())]);
        }
        return replaced is null ? body : _splicer.Splice(body, replaced) with { MaxStack = body.MaxStack + 1 };
    }

    private (FieldDefinitionModel Field, CliTypeIdentity Type)? Field(CilOperand operand) => operand switch
    {
        CilOperand.FieldInstance { Value: var field } => (field.Definition, field.FieldType),
        CilOperand.Entity { Key: var key } when key.MetadataToken >> 24 == 0x04 && _fields.GetField(key) is var field => (field, field.SignatureType),
        _ => null,
    };
}
