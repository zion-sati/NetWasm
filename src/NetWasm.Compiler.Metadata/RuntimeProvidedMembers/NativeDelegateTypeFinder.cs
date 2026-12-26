// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// Invoke carries the stub its delegate type got when its assembly was read.
internal sealed class NativeDelegateTypeFinder : INativeDelegateTypeFinder
{
    private readonly ITypeDefinitionResolver _types;
    private readonly IMethodRepository _methods;

    public NativeDelegateTypeFinder(ITypeDefinitionResolver types, IMethodRepository methods)
    {
        _types = types ?? throw new ArgumentNullException(nameof(types));
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    }

    public MethodDefinitionModel? Find(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type is { Shape: CliTypeShape.Named, IsValueType: false }
            ? _types.ResolveTypeIdentity(type).Methods.Select(_methods.GetMethod)
                .FirstOrDefault(static method => method.NativeDelegateStub is not null)
            : null;
    }
}
