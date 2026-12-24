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

internal sealed class DimensionBoundsCheckEmitter(
    IDimensionLengthEmitter lengths,
    IConditionalExceptionEmitter throws) : IDimensionBoundsCheckEmitter
{
    private readonly IDimensionLengthEmitter _lengths = lengths ?? throw new ArgumentNullException(nameof(lengths));
    private readonly IConditionalExceptionEmitter _throws = throws ?? throw new ArgumentNullException(nameof(throws));

    public void Emit(RectangularAddressSite site, RectangularShapeAccess access, int indexLocal, int dimension, IWasmInstructionWriter code)
    {
        if (site.Proof?.ProvesDimension(site.Instruction.Instruction.Offset, dimension) == true)
        {
            return;
        }

        AddressCode.Get(code, indexLocal);
        _lengths.Emit(site, access, dimension, code);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32GreaterThanOrEqualUnsigned));
        _throws.Emit(code, ManagedExceptionKind.IndexOutOfRange, site.Instruction.Context.ManagedThrowFunction);
    }
}
