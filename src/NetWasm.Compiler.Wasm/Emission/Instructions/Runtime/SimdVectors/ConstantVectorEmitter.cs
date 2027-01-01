// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// The compiler's constant vector operations. A constant vector is one v128.const of its bytes, a shuffle of one vector is
// OneVectorShuffle's, and a shuffle of two vectors is always the i8x16.shuffle it was written as.
internal sealed class ConstantVectorEmitter(ITargetLayout layouts) : InstructionCommandProvider
{
    public override ImmutableArray<InstructionCommand> Commands =>
    [
        new(CilOperation.LoadVector128, InstructionFamily.Numeric, EmitConstant),
        new(CilOperation.ShuffleConstant, InstructionFamily.Numeric, EmitShuffle),
        new(CilOperation.ShufflePairConstant, InstructionFamily.Numeric, EmitPairShuffle),
    ];

    private void EmitConstant(InstructionEmissionRequest request, IWasmInstructionWriter code)
    {
        var value = (CilOperand.VectorBytes)request.Instruction.Operand;
        VectorConstant(code, [.. Enumerable.Range(0, 16).Select(index => value[index])]);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)
            WasmLocalLayoutPlanner.GetEvaluationStackLocal(
                request.Context.StackLocals, request.Stack.Count, CliValueKind.V128, layouts.Target))));
        request.Stack.Add(CliValueKind.V128);
    }

    private void EmitShuffle(InstructionEmissionRequest request, IWasmInstructionWriter code)
    {
        var lanes = (CilOperand.VectorBytes)request.Instruction.Operand;
        var local = WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            request.Context.StackLocals, request.Stack.Count - 1, CliValueKind.V128, layouts.Target);
        OneVectorShuffle.Write(code, local, [.. Enumerable.Range(0, 16).Select(lane => lanes[lane])]);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)local)));
    }

    private void EmitPairShuffle(InstructionEmissionRequest request, IWasmInstructionWriter code)
    {
        var lanes = (CilOperand.VectorBytes)request.Instruction.Operand;
        var upper = (uint)WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            request.Context.StackLocals, request.Stack.Count - 1, CliValueKind.V128, layouts.Target);
        var lower = (uint)WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            request.Context.StackLocals, request.Stack.Count - 2, CliValueKind.V128, layouts.Target);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(lower)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(upper)));
        Shuffle(code, [.. Enumerable.Range(0, 16).Select(lane => lanes[lane])]);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned(lower)));
        request.Stack.RemoveAt(request.Stack.Count - 1);
    }
}
