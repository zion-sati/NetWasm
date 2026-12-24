// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

internal sealed class AggregateFieldProjectionReader(
    IFieldRepository fieldRepository,
    ITypeDefinitionResolver typeDefinitions,
    IValueLayoutProvider values,
    IInstanceFieldLayoutProvider fields) : IAggregateFieldProjectionReader
{
    private readonly IFieldRepository _fieldRepository = fieldRepository ?? throw new ArgumentNullException(nameof(fieldRepository));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IInstanceFieldLayoutProvider _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public AggregateFieldProjection? Read(CliTypeIdentity aggregate, CilOperand operand)
    {
        if (!TryResolve(aggregate, operand, out var layout, out var fieldType) ||
            fieldType.StackKind is not (CliValueKind.I4 or CliValueKind.I8) ||
            layout.Size != (fieldType.StackKind == CliValueKind.I4 ? sizeof(int) : sizeof(long)) ||
            layout.Offset % sizeof(int) != 0 ||
            layout.Offset < 0 ||
            layout.Offset + layout.Size > _values.GetValueLayout(aggregate).Size)
        {
            return null;
        }

        return new(layout.Offset, layout.Size, fieldType.StackKind);
    }

    // The layout and type of the instance field an operand names, when it is a field of the aggregate.
    private bool TryResolve(CliTypeIdentity aggregate, CilOperand operand, out FieldLayout layout, out CliTypeIdentity fieldType)
    {
        switch (operand)
        {
            case CilOperand.FieldInstance instance
                when !instance.Value.Definition.IsStatic && instance.Value.DeclaringType.Equals(aggregate):
                layout = _fields.GetFieldLayout(instance.Value);
                fieldType = instance.Value.FieldType;
                return true;
            case CilOperand.Entity entity when aggregate.Shape != CliTypeShape.GenericInstantiation:
                var definition = _fieldRepository.GetField(entity.Key);
                if (definition.IsStatic || definition.DeclaringType != _typeDefinitions.ResolveTypeIdentity(aggregate).Key)
                {
                    break;
                }
                layout = _fields.GetFieldLayout(entity.Key);
                fieldType = definition.SignatureType;
                return true;
        }

        layout = default;
        fieldType = null!;
        return false;
    }
}
