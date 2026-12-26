// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

internal sealed class NativeDelegateHolderFinder : INativeDelegateHolderFinder
{
    // Which fields a struct has does not depend on the pointer size.
    private const int PointerSize = 4;

    private readonly INativeDelegateTypeFinder _delegates;
    private readonly INativeStructLayoutPlanner _layouts;

    public NativeDelegateHolderFinder(INativeDelegateTypeFinder delegates, INativeStructLayoutPlanner layouts)
    {
        _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
        _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    }

    public bool Finds(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        type = type.Unmodified();
        if (type.Shape == CliTypeShape.SzArray) type = type.ElementType!.Unmodified();
        return type is { Shape: CliTypeShape.Named, IsValueType: true }
            ? _layouts.Plan(type, PointerSize) is { } layout && Holds(layout)
            : _delegates.Find(type) is not null;
    }

    private static bool Holds(NativeStructLayout layout) =>
        layout.Fields.Any(static field => field.Reference is { Kind: NativeReferenceKind.Delegate } || field.Nested is { } nested && Holds(nested));
}
