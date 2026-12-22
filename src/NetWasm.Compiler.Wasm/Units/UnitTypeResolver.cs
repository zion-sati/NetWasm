// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class UnitTypeResolver(IFieldRepository fields) : IUnitTypeResolver
{
    private const int FieldTable = 0x04;
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public CliTypeIdentity? Resolve(string name, UnitQueryArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Types.TryGetValue(name, out var named))
            return named;
        foreach (var entity in arguments.Definitions)
        {
            if ((entity.MetadataToken >>> 24) != FieldTable)
                continue;
            var fieldType = _fields.GetField(entity).SignatureType;
            if (string.Equals(fieldType.CanonicalName, name, StringComparison.Ordinal))
                return fieldType;
        }
        var open = name.LastIndexOf('[');
        if (open <= 0 || !name.EndsWith(']'))
            return null;
        if (Resolve(name[..open], arguments) is not { } element)
            return null;
        var shape = name.AsSpan(open + 1, name.Length - open - 2);
        if (shape.IsEmpty)
            return CliTypeIdentity.SzArray(element);
        if (shape is "*")
            return CliTypeIdentity.Array(element, 1);
        return shape.Trim(',').IsEmpty ? CliTypeIdentity.Array(element, shape.Length + 1) : null;
    }
}
