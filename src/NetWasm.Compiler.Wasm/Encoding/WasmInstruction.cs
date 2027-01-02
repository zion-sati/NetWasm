// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Encoding;

/// <summary>
/// Passive immutable Command representing one WebAssembly instruction.
/// </summary>
public sealed record WasmInstruction
{
    public WasmInstruction(byte opcode)
        : this(opcode, WasmInstructionOperand.None)
    {
    }

    public WasmInstruction(byte opcode, WasmInstructionOperand operand)
    {
        ArgumentNullException.ThrowIfNull(operand);
        Opcode = opcode;
        Operand = operand;
    }

    public byte Opcode { get; }

    public WasmInstructionOperand Operand { get; }

    public WasmInstructionOperandShape OperandShape => Operand.Shape;

    // For a call, the call of the program as read that it makes (CilInstruction.CallSite), or 0.
    public long CallSite { get; init; }

    public static WasmInstruction NoOperand(byte opcode) => new(opcode);

    public static WasmInstruction WithOperand(byte opcode, WasmInstructionOperand operand) =>
        new(opcode, operand);

    // A number of the program as a constant of 64 or 32 bits.
    public static WasmInstruction Constant(ProgramNumber number, bool wide) => wide
        ? new(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(new NumberConstant(number)))
        : new(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(new NumberConstant(number)));

    // How many numbers there are from the first through the last.
    public static WasmInstruction LengthConstant(ProgramNumber first, ProgramNumber last, bool wide) => wide
        ? new(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(new NumberConstant(last) { From = first }))
        : new(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(new NumberConstant(last) { From = first }));

    // A 64-bit constant with the number in its upper half.
    public static WasmInstruction UpperHalfConstant(ProgramNumber number, uint lower) =>
        new(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(new NumberConstant(number) { Lower = lower }));
}
