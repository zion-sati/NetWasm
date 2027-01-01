// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ObjectMethodBodyNamer : ISharedDispatchBodyNamer
{
    public string? Name(MethodInstanceModel declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        var definition = declaration.Definition;
        if (definition.IsStatic || declaration.DeclaringType.CanonicalName != "primitive:object") return null;
        return (definition.Name, definition.Signature.ParameterTypes.Length) switch
        {
            ("Equals", 1) => "DispatchEquals",
            ("GetHashCode", 0) => "DispatchGetHashCode",
            ("ToString", 0) => "DispatchToString",
            _ => null,
        };
    }
}
