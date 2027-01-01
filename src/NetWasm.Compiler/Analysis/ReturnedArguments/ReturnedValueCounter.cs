// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

// A struct returns the values it splits into. One that declares its size has bytes that none of them carries, and one of more
// than two, a decimal for example, is mostly worked on in memory, where returning it in parts only adds copies.
internal sealed class ReturnedValueCounter(IStructSplitShapes shapes) : IReturnedValueCounter
{
    private const int MostParts = 2;

    private readonly IStructSplitShapes _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));

    public int? Count(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.StackKind switch
        {
            _ when type.ContainsGenericParameters || type.Shape == CliTypeShape.Modified => null,
            CliValueKind.Void => 0,
            CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or CliValueKind.NativeInt or CliValueKind.ManagedReference => 1,
            CliValueKind.ValueType => _shapes.Shape(type) is { DeclaredSize: false, Leaves: <= MostParts and var parts } ? parts : null,
            _ => null,
        };
    }
}
