// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;
using static NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors.SimdVectorCode;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// The compiler's constant vector operations. A constant vector is one v128.const of its bytes. A shuffle with constant
// indices that both engines lower to one dedicated instruction (DedicatedLanePermutations, which also finds an
// immediate reading the same bytes) is i8x16.shuffle of the vector and zero, so a lane index of 16 reads zero, or of
// the vector twice when no lane reads zero, which takes two bytes where a zero constant takes 18. Any other is
// i8x16.swizzle of the vector by a constant of its lanes, where an index of 16 or more reads zero too. On aarch64
// Cranelift lowers a swizzle to a one-register tbl whose indices, a constant, stay in a register across a loop, but
// any other immediate shuffle to a two-register tbl that moves its operands into a register pair and loads its
// immediate at every use; on x64 the swizzle costs one saturating add (an ALU operation off the shuffle port) before
// the pshufb the immediate shuffle would also run. A shuffle of two vectors is always the i8x16.shuffle it was written as.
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
        var local = (uint)WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            request.Context.StackLocals, request.Stack.Count - 1, CliValueKind.V128, layouts.Target);
        byte[] bytes = [.. Enumerable.Range(0, 16).Select(lane => lanes[lane])];
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(local)));
        var readsZero = bytes.Any(static lane => lane >= 16);
        if (DedicatedLanePermutations.Equivalent(bytes, readsZero) is { } dedicated)
        {
            if (readsZero)
            {
                VectorConstant(code, new byte[16]);
            }
            else
            {
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(local)));
            }
            Shuffle(code, dedicated);
        }
        else
        {
            VectorConstant(code, bytes);
            Simd(code, I8x16Swizzle);
        }
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned(local)));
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
