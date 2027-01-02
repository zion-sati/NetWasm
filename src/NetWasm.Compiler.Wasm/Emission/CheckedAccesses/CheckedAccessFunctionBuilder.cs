// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.CheckedAccesses;

// managed.checked.<opcode>: makes one shape of access after the runtime has checked it. It takes the access's own
// operands and then, for an instruction that has one, its constant offset, so that a body needs no local of its own to
// call it. An address that wraps around once the offset is added traps here: the sum the check would see is not where
// the access goes.
internal sealed class CheckedAccessFunctionBuilder(IGeneratedFunctionWriterFactory writers, ITargetLayout layouts) :
    ICheckedAccessFunctionBuilder
{
    private readonly IGeneratedFunctionWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public WasmFunctionDefinition Build(MemoryAccessShape shape, int checkFunction)
    {
        var code = _writers.Create();
        code.Bytes.Write([0]);
        var type = shape.Kind switch
        {
            MemoryAccessKind.Scalar => Scalar(code, shape, checkFunction),
            MemoryAccessKind.Fill => Bulk(code, shape, checkFunction, CliValueKind.I4, CliValueKind.ManagedAddress),
            MemoryAccessKind.Copy => Bulk(code, shape, checkFunction, CliValueKind.ManagedAddress, CliValueKind.ManagedAddress),
            MemoryAccessKind.Initialize => Bulk(code, shape, checkFunction, CliValueKind.I4, CliValueKind.I4),
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return new(Name(shape), type, code.Snapshots.Read()) { IsNoInlining = true };
    }

    internal static string Name(MemoryAccessShape shape)
    {
        var name = $"managed.checked.{shape.Opcode:x2}";
        if (shape.Lane >= 0) name += $".lane{shape.Lane}";
        return shape.Segment >= 0 ? $"{name}.segment{shape.Segment}" : name;
    }

    private WasmFunctionType Scalar(GeneratedFunctionWriterLease code, MemoryAccessShape shape, int checkFunction)
    {
        var is64 = _layouts.Target.UsesMemory64;
        var stores = shape.Value != CliValueKind.Void;
        // The offset's parameter becomes the access's own address.
        var address = stores ? 2u : 1u;
        Get(code, 0);
        Get(code, address);
        code.Instructions.Write(WasmInstruction.NoOperand(is64 ? WasmOpcodes.I64Add : WasmOpcodes.I32Add));
        code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalTee, WasmInstructionOperand.Unsigned(address)));
        Get(code, 0);
        code.Instructions.Write(WasmInstruction.NoOperand(is64 ? WasmOpcodes.I64LessThanUnsigned : WasmOpcodes.I32LessThanUnsigned));
        code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        Get(code, address);
        code.Instructions.Write(is64
            ? WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(shape.Size))
            : WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(shape.Size)));
        Call(code, checkFunction);
        Get(code, address);
        if (stores) Get(code, 1);
        // Alignment 1, which any address satisfies, and no offset.
        Opcode(code, shape.Opcode);
        code.Bytes.Write([0, 0]);
        if (shape.Lane >= 0) code.Bytes.Write([(byte)shape.Lane]);
        return stores
            ? WasmFunctionType.Create(shape.Result, CliValueKind.ManagedAddress, shape.Value, CliValueKind.ManagedAddress)
            : WasmFunctionType.Create(shape.Result, CliValueKind.ManagedAddress, CliValueKind.ManagedAddress);
    }

    // A destination, then the instruction's second operand and its length, in the types given.
    private WasmFunctionType Bulk(
        GeneratedFunctionWriterLease code, MemoryAccessShape shape, int checkFunction, CliValueKind second, CliValueKind length)
    {
        CheckRange(code, 0, length, checkFunction);
        if (shape.Kind == MemoryAccessKind.Copy) CheckRange(code, 1, length, checkFunction);
        for (var operand = 0u; operand < 3; operand++) Get(code, operand);
        Opcode(code, shape.Opcode);
        if (shape.Segment >= 0) Unsigned(code, (uint)shape.Segment);
        // The memory the instruction names; memory.copy names its source's as well.
        code.Bytes.Write(shape.Kind == MemoryAccessKind.Copy ? [0, 0] : [0]);
        return WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress, second, length);
    }

    private void CheckRange(GeneratedFunctionWriterLease code, uint address, CliValueKind length, int checkFunction)
    {
        Get(code, address);
        Get(code, 2);
        if (length == CliValueKind.I4 && _layouts.Target.UsesMemory64)
            code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.I64ExtendI32Unsigned));
        Call(code, checkFunction);
    }

    private static void Get(GeneratedFunctionWriterLease code, uint local) =>
        code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(local)));

    private static void Call(GeneratedFunctionWriterLease code, int function) =>
        code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)function)));

    private static void Opcode(GeneratedFunctionWriterLease code, int opcode)
    {
        if (opcode < 256)
        {
            code.Bytes.Write([(byte)opcode]);
            return;
        }
        code.Bytes.Write([(byte)(opcode / 256)]);
        Unsigned(code, (uint)(opcode % 256));
    }

    private static void Unsigned(GeneratedFunctionWriterLease code, uint value)
    {
        for (; value > 0x7F; value >>= 7) code.Bytes.Write([(byte)(value | 0x80)]);
        code.Bytes.Write([(byte)value]);
    }
}
