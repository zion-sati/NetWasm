// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// Takes frames from the module's own shadow stack, whose pointer is its one global.
internal sealed class StackPointerFrameAllocator(ITargetLayout layouts, IAddressInstructionEmitter addresses) :
    IValueFrameAllocator
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public void Allocate(IWasmInstructionWriter code, int size, int frameLocal)
    {
        ArgumentNullException.ThrowIfNull(code);
        StackPointer(code, WasmOpcodes.GlobalGet);
        _addresses.Emit(code, BarebonesMemory.FrameSize(size));
        code.Write(WasmInstruction.NoOperand(Wide ? WasmOpcodes.I64Subtract : WasmOpcodes.I32Subtract));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalTee, WasmInstructionOperand.Unsigned((uint)frameLocal)));
        StackPointer(code, WasmOpcodes.GlobalSet);
    }

    // A size the stack does not have traps: a wrapped address could be one the program may write.
    public void Allocate(IWasmInstructionWriter code, Action<IWasmInstructionWriter> size)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(size);
        size(code);
        StackPointer(code, WasmOpcodes.GlobalGet);
        code.Write(WasmInstruction.NoOperand(Wide ? WasmOpcodes.I64GreaterThanUnsigned : WasmOpcodes.I32GreaterThanUnsigned));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        StackPointer(code, WasmOpcodes.GlobalGet);
        size(code);
        code.Write(WasmInstruction.NoOperand(Wide ? WasmOpcodes.I64Subtract : WasmOpcodes.I32Subtract));
        _addresses.Emit(code, -BarebonesMemory.StackAlignment);
        code.Write(WasmInstruction.NoOperand(Wide ? WasmOpcodes.I64And : WasmOpcodes.I32And));
        StackPointer(code, WasmOpcodes.GlobalSet);
        StackPointer(code, WasmOpcodes.GlobalGet);
    }

    private bool Wide => _layouts.Target.UsesMemory64;

    private static void StackPointer(IWasmInstructionWriter code, byte opcode) =>
        code.Write(WasmInstruction.WithOperand(opcode, WasmInstructionOperand.Unsigned(0)));
}
