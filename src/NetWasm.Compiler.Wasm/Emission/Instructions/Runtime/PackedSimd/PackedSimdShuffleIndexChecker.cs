// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

// An index is past 31 exactly when one of its upper three bits is set.
internal sealed class PackedSimdShuffleIndexChecker(IImplicitExceptionEmitter exceptions) : IPackedSimdShuffleIndexChecker
{
    private readonly IImplicitExceptionEmitter _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));

    public void Check(PackedSimdLowering lowering, IWasmInstructionWriter code, int argument)
    {
        PackedSimdCode.Get(code, PackedSimdCode.Argument(lowering.Request, argument));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.SimdPrefixed,
            WasmInstructionOperand.FromBytes([(byte)V128Constant, .. Enumerable.Repeat((byte)0xE0, 16)])));
        PackedSimdCode.Simd(code, V128And);
        PackedSimdCode.Simd(code, V128AnyTrue);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        _exceptions.Emit(code, ManagedExceptionKind.ArgumentOutOfRange, lowering.Request.Instruction.Context.ManagedThrowFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }
}
