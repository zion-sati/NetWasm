// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// The compiler's constant vector operations. A constant vector is one v128.const of its bytes. A shuffle with constant
// indices is i8x16.shuffle by the operand's byte lanes of the vector and zero, so a lane index of 16 reads zero, or of
// the vector twice when no lane reads zero, which takes two bytes where a zero constant takes 18. The engine lowers an
// immediate shuffle by its pattern (one pshufd or tbl for a lane permutation) where a swizzle of computed indices loads,
// biases and applies them.
internal sealed class ConstantVectorEmitter(ITargetLayout layouts) : InstructionCommandProvider
{
    public override ImmutableArray<InstructionCommand> Commands =>
    [
        new(CilOperation.LoadVector128, InstructionFamily.Numeric, EmitConstant),
        new(CilOperation.ShuffleConstant, InstructionFamily.Numeric, EmitShuffle),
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
        var local = (uint)WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            request.Context.StackLocals, request.Stack.Count - 1, CliValueKind.V128, layouts.Target);
        byte[] bytes = [.. Enumerable.Range(0, 16).Select(lane => lanes[lane])];
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(local)));
        if (bytes.Any(static lane => lane >= 16))
        {
            VectorConstant(code, new byte[16]);
        }
        else
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(local)));
        }
        Shuffle(code, bytes);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned(local)));
    }
}
