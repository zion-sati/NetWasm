// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// Appends what a NetWasm runtime answers in other modules: a function that returns the address of each method whose address
// the program takes, then one that calls through a pointer for each signature, both in the plan's order. An address is the
// method's element of the module's table (FunctionTablePlanner).
internal sealed class NativePointerFunctionAppender(ITargetLayout layouts, IGeneratedFunctionWriterFactory writers) :
    INativePointerFunctionAppender
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IGeneratedFunctionWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));

    public void Append(
        IList<WasmFunctionDefinition> functions, NativeCallbackPlan callbacks, ImmutableArray<NativeCallTrampoline> trampolines)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(callbacks);
        var wide = _layouts.Target.UsesMemory64;
        for (var element = 1; element <= callbacks.AddressedMethods.Length; element++)
        {
            functions.Add(new(
                callbacks.AddressedMethods[element - 1].GetterName!,
                WasmFunctionType.Create(CliValueKind.NativeInt),
                Body(wide
                    ? WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(element))
                    : WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(element)))));
        }
        for (var type = 0; type < trampolines.Length; type++)
        {
            functions.Add(new(trampolines[type].Symbol, trampolines[type].Type, Call(trampolines[type].Type, type)));
        }
    }

    // The arguments, then the pointer, which is the element's number.
    private byte[] Call(WasmFunctionType trampoline, int type)
    {
        var code = new List<WasmInstruction>();
        for (var local = 0; local < trampoline.Parameters.Length; local++)
        {
            code.Add(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)local)));
        }
        code.Add(WasmInstruction.WithOperand(WasmOpcodes.CallIndirect, WasmInstructionOperand.PrefixedPair((uint)type, 0)));
        return Body([.. code]);
    }

    private byte[] Body(params ReadOnlySpan<WasmInstruction> code)
    {
        var output = _writers.Create();
        // No locals.
        output.Bytes.Write([0]);
        foreach (var instruction in code) output.Instructions.Write(instruction);
        output.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return output.Snapshots.Read();
    }
}
