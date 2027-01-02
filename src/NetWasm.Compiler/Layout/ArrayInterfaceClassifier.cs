// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

internal sealed class ArrayInterfaceClassifier : IArrayInterfaceClassifier
{
    private static readonly FrozenSet<string> s_ofArrays = new[]
    {
        "System.Collections.Generic.IEnumerable`1", "System.Collections.Generic.ICollection`1", "System.Collections.Generic.IList`1",
        "System.Collections.Generic.IReadOnlyCollection`1", "System.Collections.Generic.IReadOnlyList`1",
    }.ToFrozenSet(StringComparer.Ordinal);

    public bool IsOfArrays(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type is { Shape: CliTypeShape.GenericInstantiation, ElementType.FullName: { } name } && s_ofArrays.Contains(name);
    }
}
