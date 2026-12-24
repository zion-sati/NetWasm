// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// Whether a binder could pass an argument of the constant type to the parameter: the same type, object, an
// interface or a base class of it, or a primitive it could widen to. Over-approximated, as a declined lookup only
// keeps its run-time path.
internal sealed class LookupArgumentMatcher(
    IBaseTypeResolver baseTypes,
    ITypeDefinitionResolver typeDefinitions) : ILookupArgumentMatcher
{
    private readonly IBaseTypeResolver _baseTypes = baseTypes ??
        throw new ArgumentNullException(nameof(baseTypes));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public bool Matches(CliTypeIdentity parameter, CliTypeIdentity argument)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        ArgumentNullException.ThrowIfNull(argument);
        if (parameter.Equals(argument) || parameter.CanonicalName == "primitive:object")
        {
            return true;
        }
        if (parameter.Shape == CliTypeShape.ManagedByReference || argument.Shape == CliTypeShape.ManagedByReference)
        {
            return parameter.Shape == argument.Shape && Matches(parameter.ElementType!, argument.ElementType!);
        }
        if (parameter.Shape == CliTypeShape.Primitive && argument.Shape == CliTypeShape.Primitive &&
            parameter.IsValueType && argument.IsValueType)
        {
            return true;
        }
        if (parameter.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
            !parameter.IsValueType && _typeDefinitions.ResolveTypeIdentity(parameter).IsInterface)
        {
            return true;
        }
        for (var type = _baseTypes.Resolve(argument); type is not null; type = _baseTypes.Resolve(type))
        {
            if (type.Equals(parameter))
            {
                return true;
            }
        }
        return false;
    }
}
