// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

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
}
