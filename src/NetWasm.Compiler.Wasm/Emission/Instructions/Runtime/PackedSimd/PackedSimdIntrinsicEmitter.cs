// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

// Lowers System.Runtime.Intrinsics.Wasm.PackedSimd, whose every overload is one Wasm SIMD instruction. Vector operands and
// results are v128 values, as for the portable vectors. A lane index may be a variable, so the lane shapes move the lane's
// bytes to lane 0 with a swizzle and write it with a mask; each shape has its own emitter.
internal sealed class PackedSimdIntrinsicEmitter : IRuntimeIntrinsicEmitter
{
    private readonly IReadOnlyDictionary<PackedSimdShape, IPackedSimdShapeEmitter> _shapes;

    public PackedSimdIntrinsicEmitter(IReadOnlyDictionary<PackedSimdShape, IPackedSimdShapeEmitter> shapes)
    {
        _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));
        foreach (var shape in Enum.GetValues<PackedSimdShape>())
        {
            if (!shapes.ContainsKey(shape))
            {
                throw new ArgumentException($"The PackedSimd shape {shape} has no emitter.", nameof(shapes));
            }
        }
    }

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (!PackedSimdInstructions.TryGet(request.Method.Definition, out var instruction))
        {
            throw new InvalidOperationException(
                $"{request.Method.Definition.Name} has no PackedSimd lowering.");
        }

        var wide = request.Target.UsesMemory64 &&
            PackedSimdInstructions.IsNativeWidth(request.Method.Signature);
        var floating = instruction.Name.StartsWith("f32x4", StringComparison.Ordinal) ||
            instruction.Name.StartsWith("f64x2", StringComparison.Ordinal);
        _shapes[instruction.Shape].Emit(
            new PackedSimdLowering(
                request,
                instruction,
                wide ? instruction.Wide.Opcode : instruction.Opcode,
                wide ? instruction.Wide.LaneBytes : instruction.LaneBytes,
                wide ? instruction.Wide.FlipsSign : instruction.FlipsSign,
                floating),
            code);

        var signature = request.Method.Signature;
        if (signature.ReturnType != CliValueKind.Void)
        {
            PackedSimdCode.Set(code, request.Local(0, signature.ReturnType));
        }
    }
}
