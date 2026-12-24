// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// A sealed class, string included. A sealed delegate instantiation counts only when variance cannot apply: a
// Func<IServiceProvider, object> can hold a Func<IServiceProvider, MemoryStream>, but variance never relates value-type
// arguments. An array never counts: an int[] may be a uint[], and an object[] a string[].
internal sealed class SoleRuntimeTypeClassifier(ITypeDefinitionResolver typeDefinitions) : ISoleRuntimeTypeClassifier
{
    private static readonly CliTypeIdentity String =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));

    public bool IsSole(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Equals(String) ||
            type is { IsValueType: false, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation } &&
            _typeDefinitions.ResolveTypeIdentity(type) is { IsSealed: true, IsInterface: false, IsValueType: false } definition &&
            !HasVariantReferenceArgument(type, definition);
    }

    private static bool HasVariantReferenceArgument(CliTypeIdentity type, TypeDefinitionModel definition)
    {
        if (type.Shape != CliTypeShape.GenericInstantiation) return false;
        for (var index = 0; index < definition.GenericParameterVariances.Length && index < type.TypeArguments.Length; index++)
        {
            if (definition.GenericParameterVariances[index] != CliGenericVariance.Invariant && !type.TypeArguments[index].IsValueType)
                return true;
        }
        return false;
    }
}
