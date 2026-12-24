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

// Elements are stored row-major, so the offset is (...(i0 * length1 + i1) * length2 + ...) + i(rank - 1).
internal sealed class RowMajorOffsetEmitter(IDimensionLengthEmitter lengths) : IRowMajorOffsetEmitter
{
    private readonly IDimensionLengthEmitter _lengths = lengths ?? throw new ArgumentNullException(nameof(lengths));

    public void Emit(RectangularAddressSite site, RectangularShapeAccess access, int accumulator, int indexLocal, int dimension, IWasmInstructionWriter code)
    {
        if (dimension != 0)
        {
            AddressCode.Get(code, accumulator);
            _lengths.Emit(site, access, dimension, code);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Multiply));
            AddressCode.Get(code, indexLocal);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Add));
        }
        else
        {
            AddressCode.Get(code, indexLocal);
        }
        AddressCode.Set(code, accumulator);
    }
}
