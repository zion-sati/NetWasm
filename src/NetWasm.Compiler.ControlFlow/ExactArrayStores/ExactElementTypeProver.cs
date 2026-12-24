// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

public sealed class ExactElementTypeProver(ITypeDefinitionResolver typeDefinitions) : IExactElementTypeProver
{
    private static readonly CliTypeIdentity String =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public bool Prove(CliTypeIdentity type, Dictionary<CliTypeIdentity, bool> sealedClasses)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(sealedClasses);
        if (type.Shape != CliTypeShape.SzArray || type.ElementType is not { IsValueType: false } element)
        {
            return false;
        }
        if (element.Equals(String))
        {
            return true;
        }
        if (element.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation) ||
            element.ContainsGenericParameters)
        {
            return false;
        }
        if (!sealedClasses.TryGetValue(element, out var exact))
        {
            var definition = _typeDefinitions.ResolveTypeIdentity(element);
            exact = definition.IsSealed && !definition.IsInterface;
            sealedClasses.Add(element, exact);
        }
        return exact;
    }
}
