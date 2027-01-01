// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// Runs a static constructor once in a program whose failed checks trap. The guard is 1 while it runs, so its own accesses
// to the type go on, and 2 when it has returned. A failure ends the program, so there is none to keep.
internal sealed class TrappingStaticInitializerFunctionEmitter(
    ITargetLayout layouts,
    IAddressInstructionEmitter addresses,
    IStaticConstructorCallEmitter constructors,
    IGeneratedFunctionWriterFactory writers) : IStaticInitializerFunctionEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IStaticConstructorCallEmitter _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));
    private readonly IGeneratedFunctionWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));

    public byte[] Emit(StaticInitializerFunction initializer, StaticInitializerFunctionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(initializer);
        ArgumentNullException.ThrowIfNull(plan);
        var output = _writers.Create();
        var code = output.Instructions;
        WasmLocalDeclarationWriter.Write(output.Bytes, [], _layouts.Target);
        _addresses.Emit(code, initializer.GuardAddress);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, 0)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        SetGuard(code, initializer.GuardAddress, 1);
        _constructors.Emit(code, initializer.InitializerIndex);
        SetGuard(code, initializer.GuardAddress, 2);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return output.Snapshots.Read();
    }

    private void SetGuard(IWasmInstructionWriter code, int address, int state)
    {
        _addresses.Emit(code, address);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(state)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Store, WasmInstructionOperand.Memory(2, 0)));
    }
}
