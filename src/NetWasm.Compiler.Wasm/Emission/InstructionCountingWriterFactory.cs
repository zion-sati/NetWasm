// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission;

internal interface IInstructionCountingWriterFactory
{
    CountingInstructionWriter Create(IWasmInstructionWriter writer);
}

internal sealed class InstructionCountingWriterFactory(IIntegerConstantLog constants) :
    IInstructionCountingWriterFactory
{
    private readonly IIntegerConstantLog _constants = constants ?? throw new ArgumentNullException(nameof(constants));

    public CountingInstructionWriter Create(IWasmInstructionWriter writer) =>
        new(writer, _constants);
}

// Counts the instructions written through it and records each call: the function it names and the call of the program
// as read it makes. Emission writes no return_call. The integer constants go to a log.
internal sealed class CountingInstructionWriter(IWasmInstructionWriter writer, IIntegerConstantLog constants) :
    IWasmInstructionWriter
{
    private readonly IWasmInstructionWriter _writer = writer ??
        throw new ArgumentNullException(nameof(writer));
    private readonly List<EmittedCall> _calls = [];

    public int InstructionCount { get; private set; }

    public IReadOnlyList<EmittedCall> Calls => _calls;

    public void Write(WasmInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        _writer.Write(instruction);
        InstructionCount++;
        if (instruction.Opcode == WasmOpcodes.Call)
            _calls.Add(new(instruction.Operand.UnsignedValue, instruction.CallSite));
        if (instruction.Opcode is WasmOpcodes.I32Constant or WasmOpcodes.I64Constant)
            constants.Add(instruction.Operand.Number);
    }
}

// A call a function's body makes: the function it names and the call of the program as read it makes, or 0.
internal readonly record struct EmittedCall(uint Callee, long Site);
