// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Fusion;

// System.Object's constructor, whose body does nothing.
internal sealed class ObjectCreationMethodResolver(ITypeFinder types, IMethodRepository methods) : IObjectCreationMethodResolver
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private MethodDefinitionModel? _constructor;

    public MethodInstanceModel Resolve(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var constructor = _constructor ??= _types.FindType("System.Object", "creating an object").Methods.Select(_methods.GetMethod)
            .ContractMember(static method => method is { Name: ".ctor", IsStatic: false }, "System.Object", ".ctor");
        return new(constructor, type, [], constructor.Signature) { CreatesOnly = true };
    }
}
