// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;

internal sealed class RectangularShapeReader(IRectangularArrayLayoutProvider rectangularLayouts) : IRectangularShapeReader
{
    private readonly IRectangularArrayLayoutProvider _rectangularLayouts =
        rectangularLayouts ?? throw new ArgumentNullException(nameof(rectangularLayouts));

    public RectangularShapeAccess Read(RectangularAddressSite site)
    {
        var metadata = site.Instruction.Context.ArrayMetadata;
        // A snapshot of the array's lower bounds, lengths and data, or its shape.
        var snapshot = metadata.Plan.Accesses.TryGetValue(site.Instruction.Instruction.Offset, out var slot) &&
            metadata.RectangularSlots.TryGetValue(slot, out var cached)
            ? cached
            : null;
        return new(_rectangularLayouts.Provide(), snapshot);
    }
}
