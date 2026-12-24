// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances;

internal sealed class RuntimeAsyncResumerResolver : IRuntimeAsyncResumerResolver
{
    private readonly IMethodRepository _methods;

    public RuntimeAsyncResumerResolver(IMethodRepository methods) =>
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public MethodInstanceModel Resolve(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var stub = _methods.GetMethod(new EntityKey(method.Definition.Key.Assembly, RuntimeAsyncResumers.Token(method.Definition.Key.MetadataToken)));
        return new(stub, method.DeclaringType, method.MethodArguments,
            stub.Signature.Substitute(method.DeclaringType.TypeArguments, method.MethodArguments));
    }
}
