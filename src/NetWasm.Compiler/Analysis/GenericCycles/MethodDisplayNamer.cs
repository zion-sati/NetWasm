// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GenericCycles;

internal sealed class MethodDisplayNamer(ITypeDisplayNamer types) : IMethodDisplayNamer
{
    private readonly ITypeDisplayNamer _types = types ?? throw new ArgumentNullException(nameof(types));

    // Its type and name, then its type arguments with C#'s names for primitives and without the assemblies, as Native
    // AOT's IL3054 names it.
    public string Name(MethodInstanceModel method)
    {
        var arguments = method.MethodArguments.IsEmpty
            ? ""
            : $"<{string.Join(", ", method.MethodArguments.Select(_types.Name))}>";
        return $"{_types.Name(method.DeclaringType)}.{method.Definition.Name}{arguments}";
    }
}
