// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.StructResults;

// A struct held in Wasm locals, one per field in the shape's order, that a store writes whole.
internal sealed record StoredLanes
{
    public StoredLanes(StructResultShape shape, ImmutableArray<int> locals)
    {
        ArgumentNullException.ThrowIfNull(shape);
        if (locals.Length != shape.Fields.Length) throw new ArgumentException("One local per field is required.", nameof(locals));
        Shape = shape;
        Locals = locals;
    }

    public StructResultShape Shape { get; }

    public ImmutableArray<int> Locals { get; }
}
