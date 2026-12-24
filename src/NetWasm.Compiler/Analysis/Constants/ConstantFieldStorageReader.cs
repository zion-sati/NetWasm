// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class ConstantFieldStorageReader(ITypeDefinitionResolver typeDefinitions) : IConstantFieldStorageReader
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));

    public ConstantFieldStorage? Read(CliTypeIdentity signature)
    {
        ArgumentNullException.ThrowIfNull(signature);
        if (signature is
            {
                IsValueType: false, Shape: not (CliTypeShape.GenericTypeParameter or
                CliTypeShape.GenericMethodParameter or CliTypeShape.ManagedByReference or CliTypeShape.UnmanagedPointer or
                CliTypeShape.FunctionPointer or CliTypeShape.Modified)
            })
        {
            return new(true, signature);
        }
        if (signature.Shape == CliTypeShape.Primitive) return new(false, signature);
        if (signature.Shape != CliTypeShape.Named || !signature.IsValueType) return null;
        var definition = _typeDefinitions.ResolveTypeIdentity(signature);
        return definition.IsEnum && definition.EnumUnderlyingType.Shape == CliTypeShape.Primitive
            ? new(false, definition.EnumUnderlyingType)
            : null;
    }
}
