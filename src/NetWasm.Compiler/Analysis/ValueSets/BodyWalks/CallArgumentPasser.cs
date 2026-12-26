// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal sealed class CallArgumentPasser(ITypedValueFlow values) : ICallArgumentPasser
{
    private readonly ITypedValueFlow _values = values ?? throw new ArgumentNullException(nameof(values));

    public void Pass(ValueWalk walk, MethodInstanceModel callee, string? site)
    {
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(callee);
        var parameters = callee.Signature.ParameterSignatureTypes;
        for (var index = parameters.Length - 1; index >= 0; index--)
        {
            _values.Flow(walk, walk.Pop(),
                site is null
                    ? ValueNodeKey.Parameter(callee, index + callee.FirstParameterArgument)
                    : new(ValueNodeKind.Argument, site, index),
                parameters[index]);
        }
    }
}
