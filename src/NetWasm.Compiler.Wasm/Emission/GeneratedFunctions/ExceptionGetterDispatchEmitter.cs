// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class ExceptionGetterDispatchEmitter(ITargetLayout layouts) : IExceptionGetterDispatchEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    // tag - 1 < TagLimit - 1, unsigned, takes tags 1 to TagLimit - 1 and no
    // object. The tag's getter replaces it with the exception to throw, or, for
    // a kind that stops the program, reports the stop before the trap.
    public void Emit(IWasmInstructionWriter code, IReadOnlyDictionary<int, int> getters)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(getters);
        var wide = _layouts.Target.UsesMemory64;
        void Constant(int value) => code.Write(wide
            ? WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(value))
            : WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(value)));
        void Argument() => code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(0)));
        Argument();
        Constant(1);
        code.Write(WasmInstruction.NoOperand(wide ? WasmOpcodes.I64Subtract : WasmOpcodes.I32Subtract));
        Constant(RuntimeExceptionGetters.TagLimit - 1);
        code.Write(WasmInstruction.NoOperand(wide ? WasmOpcodes.I64LessThanUnsigned : WasmOpcodes.I32LessThanUnsigned));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        foreach (var (tag, getter) in getters.OrderBy(static pair => pair.Key))
        {
            Argument();
            Constant(tag);
            code.Write(WasmInstruction.NoOperand(wide ? WasmOpcodes.I64Equal : WasmOpcodes.I32Equal));
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)getter)));
            if (RuntimeExceptionGetters.Stops(RuntimeExceptionGetters.KindOf(tag)))
            {
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
            }
            else
            {
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned(0)));
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(1)));
            }
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        }
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }
}
