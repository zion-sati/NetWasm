// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal sealed class ConstructibleTypeChecker(ISupportedStructChecker structs, ITypeDefinitionResolver typeDefinitions) : IConstructibleTypeChecker
{
    private readonly ISupportedStructChecker _structs = structs ?? throw new ArgumentNullException(nameof(structs));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public bool Check(CliTypeIdentity type)
    {
        if (type.ContainsGenericParameters ||
            type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation or CliTypeShape.Primitive))
        {
            return false;
        }
        if (type.IsValueType)
        {
            // The only primitive value types that declare constructors are the native integers.
            return type.Shape == CliTypeShape.Primitive || _structs.Check(type);
        }
        var definition = _typeDefinitions.ResolveTypeIdentity(type);
        return !definition.IsAbstract && !definition.IsInterface;
    }
}
