// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal sealed class ClassConstructorStarter(IEnumerable<MethodInstanceModel> constructors, RunningCode code) : IClassConstructorStarter
{
    private readonly Dictionary<string, MethodInstanceModel[]> _constructors = (constructors ?? throw new ArgumentNullException(nameof(constructors)))
        .GroupBy(static constructor => constructor.DeclaringType.CanonicalName, StringComparer.Ordinal)
        .ToDictionary(static group => group.Key, static group => group.ToArray(), StringComparer.Ordinal);
    private readonly RunningCode _code = code ?? throw new ArgumentNullException(nameof(code));

    public void Start(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!_constructors.Remove(type.CanonicalName, out var constructors)) return;
        foreach (var constructor in constructors) _code.Reach(constructor);
    }
}
