// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;
// Replaces the x86 and Arm instruction sets' IsSupported queries (Fma.IsSupported, AdvSimd.Arm64.IsSupported and the
// rest, nested classes included) with false: NetWasm never targets those instruction sets, so the value depends on
// nothing a program can change. The constant-branch rules that follow then remove the paths they guard before
// reachability at every optimization level, as the managed inliner does from O1 up; O0 does not inline, and would
// otherwise reach what those paths call (Math.FusedMultiplyAdd's native fma), imports O1 never reaches. The vector
// types' IsHardwareAccelerated answer what their CoreLib getter returns (Vector128 and Vector<T> true, Vector64, Vector256
// and Vector512 false), the constant inlining takes from O1 up: unfolded at O0, Vector256.Asin's path through Vector64
// reached the scalar float.Asin and its asinf import.
internal sealed class HardwareIntrinsicSupportCallRewriter(
    ICalledMethodResolver calledMethods,
    ISymbolFormatter symbols,
    ICalleeMethodBodyReader calleeBodies) : IMethodRewriteRule
{
    private static readonly HashSet<string> AcceleratedVectorTypes = new(StringComparer.Ordinal)
    {
        "System.Numerics.Vector", "System.Runtime.Intrinsics.Vector64", "System.Runtime.Intrinsics.Vector128",
        "System.Runtime.Intrinsics.Vector256", "System.Runtime.Intrinsics.Vector512",
    };

    private const string X86Namespace = "System.Runtime.Intrinsics.X86.";
    private const string ArmNamespace = "System.Runtime.Intrinsics.Arm.";

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions.ToArray();
        var changed = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            var call = instructions[index];
            if (call.Operation != CilOperation.Call ||
                calledMethods.Resolve(call) is not { Definition.IsStatic: true } target ||
                Answer(target) is not { } answer)
            {
                continue;
            }
            instructions[index] = call with
            {
                Operation = CilOperation.LoadInt32,
                Operand = new CilOperand.ConstantI4(answer),
            };
            changed = true;
        }
        return changed ? body with { Instructions = [.. instructions] } : body;
    }

    private int? Answer(MethodInstanceModel target)
    {
        var type = symbols.Format(target.Definition.DeclaringType);
        if (target.Definition.Name == "get_IsSupported" && IsForeignInstructionSet(type)) return 0;
        // A program's own Vector128 answers what it was written to answer, not what CoreLib's getter does.
        if (target.Definition.Name != "get_IsHardwareAccelerated" || !AcceleratedVectorTypes.Contains(type) ||
            !CoreLibrary.Declares(target.Definition.DeclaringType) ||
            !target.Signature.ParameterTypes.IsEmpty || !calleeBodies.TryReadMethodBody(target, out var body))
        {
            return null;
        }
        // The getter's own constant, as the inliner takes it.
        var instructions = body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        return instructions is [{ Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } }, { Operation: CilOperation.Return }]
            ? value
            : null;
    }

    private static bool IsForeignInstructionSet(string type) =>
        type.StartsWith(X86Namespace, StringComparison.Ordinal) ||
        type.StartsWith(ArmNamespace, StringComparison.Ordinal);
}
