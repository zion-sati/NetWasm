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

// An array of rank two or more has the rank of its static type, so its lengths are read from its shape without asking the
// runtime which kind of array it is.
internal sealed class DimensionLengthEmitter(ITargetLayout layouts) : IDimensionLengthEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public void Emit(RectangularAddressSite site, RectangularShapeAccess access, int dimension, IWasmInstructionWriter code)
    {
        if (access.Snapshot is { } snapshot)
        {
            AddressCode.Get(code, snapshot.Dimensions[dimension].Length);
            return;
        }

        AddressCode.Get(code, site.ArrayLocal);
        ManagedMemoryEmitter.EmitReferenceLoad(code, _layouts.Target, access.Shape.ShapePointerOffset);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Load,
            WasmInstructionOperand.Memory(
                2,
                (uint)(dimension * access.Shape.DimensionSize + access.Shape.DimensionLengthOffset))));
    }
}
