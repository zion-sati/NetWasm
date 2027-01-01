// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Analysis.Attributes;

// The C# compiler annotates a type with two attributes of its own, and moves them between the type and its members as members come
// and go. A query that takes every attribute gets them, and so does one that names them: each assembly may have its own two, so
// they are known by name. The mark of a class with extension methods comes and goes with those. None is inherited, so only the type that
// is asked matters.
internal sealed class AskedAnnotationReader(ITypeDefinitionResolver definitions, CliTypeIdentity objectType, CliTypeIdentity attributeType) : IAskedAnnotationReader
{
    private const string Extension = "System.Runtime.CompilerServices.ExtensionAttribute";

    private readonly ITypeDefinitionResolver _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly CliTypeIdentity _objectType = objectType ?? throw new ArgumentNullException(nameof(objectType));
    private readonly CliTypeIdentity _attributeType = attributeType ?? throw new ArgumentNullException(nameof(attributeType));

    public AskedMember? Read(AttributeQueryEntry query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var asksForAll = query.FilterType == _objectType || query.FilterType == _attributeType;
        // An assembly's other attributes are its own to keep.
        if (query.TargetAssembly is { } assembly)
            return asksForAll || query.FilterType.FullName == Extension ? new(MemberLookupKind.ExtensionMark, assembly.Name) : null;
        // A module, which has no target type, keeps what it has. A type known only at run time has none either, and is never asked for
        // every attribute.
        if (query.TargetType is { } target && (asksForAll || Names(query.FilterType)))
            return new(MemberLookupKind.Annotations, _definitions.ResolveTypeIdentity(target).Name);
        return query.TargetType is null && Names(query.FilterType) ? new(MemberLookupKind.Annotations, null) : null;
    }

    private static bool Names(CliTypeIdentity filter) =>
        filter.FullName is Extension or "System.Runtime.CompilerServices.NullableAttribute" or "System.Runtime.CompilerServices.NullableContextAttribute";
}
