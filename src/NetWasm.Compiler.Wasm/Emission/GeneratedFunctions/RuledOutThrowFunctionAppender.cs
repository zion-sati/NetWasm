// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// managed.throw.ruledout.<exceptions>: what an instruction's checks throw through in a module that verifies its proofs.
// An exception the proofs ruled out traps, so no handler hides the wrong proof, and the trap's stack trace names the
// exceptions and the method. Any other exception is the program's own and goes to managed.throw.
internal sealed class RuledOutThrowFunctionAppender(IGeneratedFunctionWriterFactory writers, ITargetLayout layouts) :
    IRuledOutThrowFunctionAppender
{
    private static readonly (RuledOutExceptions Exception, ManagedExceptionKind Kind)[] Kinds =
    [
        (RuledOutExceptions.NullReference, ManagedExceptionKind.NullReference),
        (RuledOutExceptions.IndexOutOfRange, ManagedExceptionKind.IndexOutOfRange),
        (RuledOutExceptions.DivideByZero, ManagedExceptionKind.DivideByZero),
        (RuledOutExceptions.Overflow, ManagedExceptionKind.Overflow),
        (RuledOutExceptions.ArrayTypeMismatch, ManagedExceptionKind.ArrayTypeMismatch),
    ];

    private readonly IGeneratedFunctionWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public void Append(IList<WasmFunctionDefinition> functions, FunctionIndexMap indices)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(indices);
        if (!indices.FirstRuledOutThrow.IsPresent) return;
        for (var ruledOut = RuledOutExceptions.None + 1; ruledOut <= RuledOutExceptions.All; ruledOut++)
            functions.Add(Create(ruledOut, indices.ManagedThrowFunctionIndex.Value));
    }

    private WasmFunctionDefinition Create(RuledOutExceptions ruledOut, int throwFunction)
    {
        var code = _writers.Create();
        code.Bytes.Write([0]);
        foreach (var (exception, kind) in Kinds)
        {
            if (!ruledOut.HasFlag(exception)) continue;
            var tag = RuntimeExceptionGetters.Tag(kind);
            code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(0)));
            code.Instructions.Write(_layouts.Target.UsesMemory64
                ? WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(tag))
                : WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(tag)));
            code.Instructions.Write(WasmInstruction.NoOperand(_layouts.Target.UsesMemory64 ? WasmOpcodes.I64Equal : WasmOpcodes.I32Equal));
            code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
            code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
            code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        }
        code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(0)));
        code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)throwFunction)));
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return new(
            "managed.throw.ruledout." + ruledOut.ToString().Replace(", ", ".", StringComparison.Ordinal),
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedReference),
            code.Snapshots.Read())
        {
            IsNoInlining = true,
        };
    }
}
