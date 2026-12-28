// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

/// <summary>
/// Reads no method that a patch may give another body: a caller that holds what such a method does would have to be compiled
/// again with it. The caller calls it instead.
/// </summary>
internal sealed class LastingMethodBodyReader(ICalleeMethodBodyReader bodies, IReplaceableMethodClassifier replaceable) : ICalleeMethodBodyReader
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IReplaceableMethodClassifier _replaceable = replaceable ?? throw new ArgumentNullException(nameof(replaceable));

    public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body)
    {
        ArgumentNullException.ThrowIfNull(method);
        body = null;
        return !_replaceable.IsReplaceable(method) && _bodies.TryReadMethodBody(method, out body);
    }

    public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body)
    {
        ArgumentNullException.ThrowIfNull(method);
        body = null;
        return !_replaceable.IsReplaceable(method.Definition) && _bodies.TryReadMethodBody(method, out body);
    }
}
