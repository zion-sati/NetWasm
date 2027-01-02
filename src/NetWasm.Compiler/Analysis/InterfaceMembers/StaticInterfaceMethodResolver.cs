// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

// A type implements a static virtual interface method only by a MethodImpl, which C# writes for an implicit implementation too, so
// a static method that merely has the name is none. From the type up its bases, the first type with one decides, for the
// interface exactly before one variance converts to it. With none, the most specific default implementation runs.
internal sealed class StaticInterfaceMethodResolver(
    IExplicitImplementationFinder explicitImplementations,
    IDefaultImplementationFinder defaultImplementations,
    IVariantDeclarationReader declarations,
    IBaseTypeResolver baseTypes) : IStaticInterfaceMethodResolver
{
    private readonly IExplicitImplementationFinder _explicitImplementations =
        explicitImplementations ?? throw new ArgumentNullException(nameof(explicitImplementations));
    private readonly IDefaultImplementationFinder _defaultImplementations =
        defaultImplementations ?? throw new ArgumentNullException(nameof(defaultImplementations));
    private readonly IVariantDeclarationReader _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));
    private readonly IBaseTypeResolver _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));

    public MethodInstanceModel? Resolve(CliTypeIdentity type, MethodInstanceModel declaration)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(declaration);
        for (var current = type; current is not null; current = _baseTypes.Resolve(current))
        {
            foreach (var declared in _declarations.Read(current, declaration))
            {
                if (_explicitImplementations.Find(current, declared, variant: false) is { } body)
                    return body;
            }
        }
        return _defaultImplementations.Find(type, declaration);
    }
}
