// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The field an inline array of references repeats (RECEIVER_TYPE_FLOW_DESIGN.md, 11.6).
internal interface IReceiverFlowInlineArrays
{
    // The field of an inline array whose type is the element type, or null for any other pair. A view of the array as
    // its element (InlineArrayAsSpan's and InlineArrayElementRef's Unsafe.As) reads and writes that field: every element
    // is the one field repeated, so the view is typed and holds no references as data.
    FlowNodeKey? ElementField(CliTypeIdentity array, CliTypeIdentity element);
}

internal sealed class ReceiverFlowInlineArrays(ITypeDefinitionResolver typeDefinitions, IFieldRepository fields)
    : IReceiverFlowInlineArrays
{
    private readonly ITypeDefinitionResolver _typeDefinitions =
        typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public FlowNodeKey? ElementField(CliTypeIdentity array, CliTypeIdentity element)
    {
        ArgumentNullException.ThrowIfNull(array);
        ArgumentNullException.ThrowIfNull(element);
        array = Unmodified(array);
        if (!array.IsValueType || !ReceiverFlowCompositeTypes.Contains(array, _typeDefinitions)) return null;
        var definition = _typeDefinitions.ResolveTypeIdentity(array);
        if (definition.InlineArrayLength == 0) return null;
        var arguments = array.Shape == CliTypeShape.GenericInstantiation ? array.TypeArguments : [];
        // An inline array declares exactly one instance field (a literal is static); the runtime refuses to load one
        // with more, and a view of it stays data.
        var instance = definition.Fields.Where(key => !_fields.GetField(key).IsStatic).Take(2).ToArray();
        if (instance is not [var key]) return null;
        var type = _fields.GetField(key).SignatureType;
        return Unmodified(arguments.IsEmpty ? type : type.Substitute(arguments)) == Unmodified(element)
            ? ReceiverFlowFieldKeys.Of(key, array)
            : null;
    }

    private static CliTypeIdentity Unmodified(CliTypeIdentity type)
    {
        while (type.Shape == CliTypeShape.Modified) type = type.ElementType!;
        return type;
    }
}
