// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

internal sealed class TypeInitializationReader(ITypeRepository types, IMethodRepository methods) : ITypeInitializationReader
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public TypeInitialization Read(EntityKey type)
    {
        var definition = _types.GetTypeDefinition(type);
        return definition.FindStaticConstructor(_methods) is null ? TypeInitialization.None
            : definition.IsBeforeFieldInit ? TypeInitialization.OnAccess
            : TypeInitialization.Precise;
    }
}
