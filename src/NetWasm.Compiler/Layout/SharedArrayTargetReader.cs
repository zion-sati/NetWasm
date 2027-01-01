// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

// An array of a reference element, or an interface that a vector of a reference type has for its element.
internal sealed class SharedArrayTargetReader(IArrayInterfaceClassifier interfaces) : ISharedArrayTargetReader
{
    private readonly IArrayInterfaceClassifier _interfaces = interfaces ?? throw new ArgumentNullException(nameof(interfaces));

    public SharedArrayTarget? Read(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var target = type.Shape switch
        {
            CliTypeShape.SzArray => new(type.ElementType!, 0),
            CliTypeShape.Array => new(type.ElementType!, type.ArrayRank),
            _ => _interfaces.IsOfArrays(type) ? new SharedArrayTarget(type.TypeArguments[0], 0) : null,
        };
        return target is not null && IsReference(target.Element) ? target : null;
    }

    // A pointer, function pointer or by-reference type is a value type here, and a generic parameter is open.
    private static bool IsReference(CliTypeIdentity type) =>
        !type.IsValueType && !type.ContainsGenericParameters && !SharedArrayShapes.IsElement(type);
}
