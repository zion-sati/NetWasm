// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// The type parameters an instantiation can grow through (GenericCycleSession).
internal sealed class NamedParameterFactReader(INamedParameterReader parameters) : ICalleeFactReader
{
    private readonly INamedParameterReader _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));

    public string? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return method.IsConstructed && _parameters.Read(method) is { } named
            ? string.Concat(named.Select(static parameter => parameter ? '1' : '0'))
            : null;
    }
}
