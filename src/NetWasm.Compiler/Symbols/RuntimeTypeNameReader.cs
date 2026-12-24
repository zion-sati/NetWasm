// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Symbols;

// Type.Name and Type.Namespace of a named type or an instantiation of one, as .NET reports them: a nested type's
// simple name, and its outermost declaring type's namespace.
internal sealed class RuntimeTypeNameReader : IRuntimeTypeNameReader
{
    public (string Name, string? Namespace) Read(TypeDefinitionModel definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var separator = definition.Name.LastIndexOf('+');
        return (
            separator < 0 ? definition.Name : definition.Name[(separator + 1)..],
            definition.Namespace.Length == 0 ? null : definition.Namespace);
    }
}
