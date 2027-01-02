// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Replaces calls to CoreLib's RelaxedSimd.IsSupported with the build's setting, so the constant-branch rules that follow
// remove what it guards (a fused multiply-add's relaxed path, a program's own) before reachability at every optimization level when the build has none.
internal sealed class RelaxedSimdSupportCallRewriter(
    ICalledMethodResolver calledMethods,
    ISymbolFormatter symbols,
    bool relaxedSimd) : IMethodRewriteRule
{
    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions.ToArray();
        var changed = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            var call = instructions[index];
            if (call.Operation != CilOperation.Call || calledMethods.Resolve(call) is not { } target || !IsSupportQuery(target))
            {
                continue;
            }
            instructions[index] = call with
            {
                Operation = CilOperation.LoadInt32,
                Operand = new CilOperand.ConstantI4(relaxedSimd ? 1 : 0),
            };
            changed = true;
        }
        return changed ? body with { Instructions = [.. instructions] } : body;
    }

    // A program's own type of that name is not CoreLib's.
    private bool IsSupportQuery(MethodInstanceModel target) =>
        target.Definition is { IsStatic: true, Name: "get_IsSupported" } &&
        CoreLibrary.Declares(target.Definition.DeclaringType) &&
        symbols.Format(target.Definition.DeclaringType) == RelaxedSimdInstructions.DeclaringType;
}
