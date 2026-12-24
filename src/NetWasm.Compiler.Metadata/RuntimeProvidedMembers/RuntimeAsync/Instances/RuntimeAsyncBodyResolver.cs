// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances;

internal sealed class RuntimeAsyncBodyResolver : IRuntimeAsyncBodyResolver
{
    private readonly IMethodRepository _methods;

    public RuntimeAsyncBodyResolver(IMethodRepository methods) =>
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public MethodInstanceModel Resolve(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return RuntimeAsyncBodies.Over(_methods.GetMethod(method.Definition.RuntimeAsyncBody ??
            throw new ArgumentException("not a runtime-async method with a separate body", nameof(method))), method);
    }
}
