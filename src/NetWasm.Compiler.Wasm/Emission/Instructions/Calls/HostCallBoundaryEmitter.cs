// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

// Anything the host throws unwinds to a catch_all and raises JSException:
//   block (result t)  block  try_table (result t) (catch_all 0)
//     arguments, call  end  br 1  end  throw JSException  end
internal sealed class HostCallBoundaryEmitter(ITargetLayout layouts, IImplicitExceptionEmitter exceptions) : IHostCallBoundaryEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IImplicitExceptionEmitter _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));

    public void Emit(IWasmInstructionWriter code, CliValueKind resultType, OptionalFunctionIndex throwFunction, Action emitCall)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(emitCall);
        var result = resultType == CliValueKind.Void
            ? WasmOpcodes.EmptyBlockType
            : (byte)WasmValueTypes.FromCli(resultType, _layouts.Target);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Block, WasmInstructionOperand.BlockType(result)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Block, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.TryTable, WasmInstructionOperand.TryTableCatchAll(result, 0)));
        emitCall();
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(1)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        _exceptions.Emit(code, ManagedExceptionKind.JSException, throwFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }
}
