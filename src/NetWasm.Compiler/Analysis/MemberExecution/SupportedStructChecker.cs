// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal sealed class SupportedStructChecker(INullableTypeResolver nullableTypes, ITypeDefinitionResolver typeDefinitions) : ISupportedStructChecker
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ??
        throw new ArgumentNullException(nameof(nullableTypes));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public bool Check(CliTypeIdentity type) =>
        type.StackKind == CliValueKind.ValueType &&
        NamesDefinition(type) &&
        !type.ContainsGenericParameters &&
        _nullableTypes.Resolve(type) is null &&
        !_typeDefinitions.ResolveTypeIdentity(type).IsByRefLike;

    // A named type always carries its assembly and full name.
    private static bool NamesDefinition(CliTypeIdentity type) =>
        (type.Shape == CliTypeShape.GenericInstantiation ? type.ElementType! : type).Shape == CliTypeShape.Named;
}
