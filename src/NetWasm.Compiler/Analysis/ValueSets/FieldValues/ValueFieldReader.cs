// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

// One node per field definition, and one per instantiation of a generic type's field, as the receiver flow's.
internal sealed class ValueFieldReader(IFieldRepository fields, ITypeIdentityResolver typeIdentities) : IValueFieldReader
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ITypeIdentityResolver _typeIdentities = typeIdentities ?? throw new ArgumentNullException(nameof(typeIdentities));
    private readonly Dictionary<CilOperand, ValueField> _known = [];

    public ValueField? Read(CilOperand operand)
    {
        ArgumentNullException.ThrowIfNull(operand);
        if (operand is not (CilOperand.FieldInstance or CilOperand.Entity)) return null;
        if (_known.TryGetValue(operand, out var known)) return known;
        return _known[operand] = operand is CilOperand.FieldInstance { Value: var instance }
            ? Field(instance.Definition, instance.DeclaringType)
            : Field(_fields.GetField(((CilOperand.Entity)operand).Key), null);
    }

    private ValueField Field(FieldDefinitionModel definition, CliTypeIdentity? instance) => new(
        new(ValueNodeKind.Field, ReceiverFlowFieldKeys.Of(definition.Key, instance).Owner), definition,
        instance ?? _typeIdentities.GetTypeIdentity(definition.DeclaringType));
}
