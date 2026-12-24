// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// RuntimeHelpers.IsKnownConstant whose argument constant folding did not know as a constant once inlining has settled
// answers false, as .NET's JIT answers it for an argument it does not see as a constant: the call becomes a pop of its
// argument and ldc.i4.0, whose branch branch folding then decides (ConstantCallFoldingRule). The arm a constant would
// take goes before the passes after inlining, which it would otherwise cost (MathF.SinCos's pair of Sin and Cos calls
// kept its caller a value frame). Constant folding runs after the last inlining, so a call left here has no constant
// argument; emission answers false for a call no optimization reaches, as it does with constant folding off.
internal sealed class UnfoldedKnownConstantRewriter(IRuntimeIntrinsicRegistry intrinsics, bool enabled) : IMethodRewriteRule
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        var instructions = body.Instructions;
        List<CilInstruction>[]? replacements = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is not { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } call ||
                !_intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic) ||
                intrinsic != RuntimeIntrinsic.IsKnownConstant)
            {
                continue;
            }
            replacements ??= new List<CilInstruction>[instructions.Length];
            replacements[index] =
            [
                call with { Operation = CilOperation.Pop, Operand = new CilOperand.None() },
                new CilInstruction(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            ];
        }
        if (replacements is null) return body;
        for (var index = 0; index < instructions.Length; index++)
        {
            replacements[index] ??= [instructions[index]];
        }
        return RenumberedInstructions.Splice(body, replacements);
    }
}
