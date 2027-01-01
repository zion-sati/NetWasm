// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// An entry readies the runtime, and runs the module initializers once, by calling the module's
// runtime initializer. One that the host calls again and again asks first whether the runtime is still to start.
internal sealed class EntryRuntimeInitializer : IEntryRuntimeInitializer
{
    public void Initialize(
        GeneratedFunctionWriterLease code,
        RuntimeInitializationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(plan);
        var index = plan.InitializerFunctionIndex ?? throw new InvalidOperationException(
            "Runtime initialization requires the module's initializer function.");
        if (plan.EntryTests?.Start is not { } test)
        {
            Call(code, index);
            return;
        }
        Call(code, test.FunctionIndex);
        if (!test.StartsWhen) code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Instructions.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        Call(code, index);
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private static void Call(GeneratedFunctionWriterLease code, int index) =>
        code.Instructions.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)index)));
}
