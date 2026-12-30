// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Analysis.Attributes;

// The C# compiler annotates a type with two attributes of its own, and moves them between the type and its members as members come
// and go. A query that takes every attribute gets them, and so does one that names them: each assembly may have its own two, so
// they are known by name. They are not inherited, so only the type that is asked matters.
internal sealed class AskedAnnotationReader(ITypeDefinitionResolver definitions, CliTypeIdentity objectType, CliTypeIdentity attributeType) : IAskedAnnotationReader
{
    private readonly ITypeDefinitionResolver _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly CliTypeIdentity _objectType = objectType ?? throw new ArgumentNullException(nameof(objectType));
    private readonly CliTypeIdentity _attributeType = attributeType ?? throw new ArgumentNullException(nameof(attributeType));

    public AskedMember? Read(AttributeQueryEntry query)
    {
        ArgumentNullException.ThrowIfNull(query);
        // An assembly and a module, which have no target type, keep what they have. A type known only at run time has none either, and
        // is never asked for every attribute.
        if (query.TargetType is { } target && (query.FilterType == _objectType || query.FilterType == _attributeType || Names(query.FilterType)))
            return new(MemberLookupKind.Annotations, _definitions.ResolveTypeIdentity(target).Name);
        return query is { TargetType: null, TargetAssembly: null } && Names(query.FilterType) ? new(MemberLookupKind.Annotations, null) : null;
    }

    private static bool Names(CliTypeIdentity filter) =>
        filter.FullName is "System.Runtime.CompilerServices.NullableAttribute" or "System.Runtime.CompilerServices.NullableContextAttribute";
}
