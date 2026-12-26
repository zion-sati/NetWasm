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

internal sealed class DimensionIndexNormalizer(ITargetLayout layouts) : IDimensionIndexNormalizer
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public void Emit(RectangularAddressSite site, RectangularShapeAccess access, int indexLocal, int dimension, IWasmInstructionWriter code)
    {
        if (!site.Instruction.Context.CreatesBoundedArrays) return;
        AddressCode.Get(code, indexLocal);
        if (access.Snapshot is { } snapshot)
        {
            AddressCode.Get(code, snapshot.Dimensions[dimension].LowerBound);
        }
        else
        {
            AddressCode.Get(code, site.ArrayLocal);
            ManagedMemoryEmitter.EmitReferenceLoad(code, _layouts.Target, access.Shape.ShapePointerOffset);
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Load,
                WasmInstructionOperand.Memory(2, (uint)access.Shape.LowerBoundOffset(site.Rank, dimension))));
        }
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Subtract));
        AddressCode.Set(code, indexLocal);
    }
}
