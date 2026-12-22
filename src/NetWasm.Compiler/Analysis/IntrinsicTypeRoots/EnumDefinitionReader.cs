// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

internal sealed class EnumDefinitionReader(ITypeDefinitionResolver typeDefinitions) : IEnumDefinitionReader
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));

    public TypeDefinitionModel? Read(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!type.IsValueType || type.ContainsGenericParameters ||
            type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation))
        {
            return null;
        }
        var definition = _typeDefinitions.ResolveTypeIdentity(type);
        return definition.IsEnum ? definition : null;
    }
}
