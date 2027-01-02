// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Core;

/// <summary>The methods of the assemblies a hot-reload build names.</summary>
public sealed class AssemblyMethodClassifier(IReadOnlySet<string> assemblies) : IReplaceableMethodClassifier
{
    private readonly IReadOnlySet<string> _assemblies = assemblies ?? throw new ArgumentNullException(nameof(assemblies));

    public bool IsReplaceable(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _assemblies.Contains(method.Key.Assembly.Name);
    }
}
