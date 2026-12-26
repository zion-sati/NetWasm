// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// The parameterless constructor, whatever its accessibility, as desktop .NET calls it. Desktop .NET fails such a call when
// the handle type is abstract or has no such constructor; NetWasm fails the build.
internal sealed class NativeHandleConstructorResolver(ITypeDefinitionResolver definitions, IMethodRepository methods)
    : INativeHandleConstructorResolver
{
    private readonly ITypeDefinitionResolver _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public MethodInstanceModel Resolve(CliTypeIdentity type, HandleKind kind, string position, string method)
    {
        var definition = _definitions.ResolveTypeIdentity(type);
        var family = kind == HandleKind.Safe ? "SafeHandle" : "CriticalHandle";
        if (definition.IsAbstract)
        {
            throw NativeInteropRejection.For(method, $"A {family} {position} must not be abstract: the stub makes the handle.");
        }
        var constructor = definition.Methods.Select(_methods.GetMethod).SingleOrDefault(candidate =>
            candidate.Name == ".ctor" && !candidate.IsStatic && candidate.Signature.ParameterTypes.IsEmpty) ??
            throw NativeInteropRejection.For(method,
                $"A {family} {position} must have a parameterless constructor: the stub makes the handle.");
        return new(constructor, type, [], constructor.Signature);
    }
}
