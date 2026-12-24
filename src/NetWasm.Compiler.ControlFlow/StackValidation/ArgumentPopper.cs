// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

internal sealed class ArgumentPopper(ICoercedValuePopper values) : IArgumentPopper
{
    private readonly ICoercedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public void Pop(EvaluationStack stack, ImmutableArray<CliValueKind> parameterTypes)
    {
        for (var index = parameterTypes.Length - 1; index >= 0; index--)
        {
            _values.Pop(stack, parameterTypes[index]);
        }
    }
}
