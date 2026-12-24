// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances;

internal sealed class RuntimeAsyncOwnerResolver : IRuntimeAsyncOwnerResolver
{
    private readonly IMethodRepository _methods;

    public RuntimeAsyncOwnerResolver(IMethodRepository methods) =>
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public MethodInstanceModel Resolve(MethodInstanceModel body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var method = _methods.GetMethod(body.Definition.RuntimeAsyncBodyOf ??
            throw new ArgumentException("not a runtime-async body", nameof(body)));
        var parameters = body.Signature.ParameterSignatureTypes;
        return new(method, body.DeclaringType, body.MethodArguments,
            new MethodSignatureModel(body.Signature.ReturnSignatureType, parameters.RemoveAt(parameters.Length - 1)));
    }
}
