// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// Loads the object a delegate was made over from where the delegate took it. A lambda that is called directly reads it from
// the delegate, and that read alone can keep the delegate, and with it the object of what the lambda captured.
internal sealed class HeldDelegateTargetRewriter(IHeldDelegateTargetFinder targets) : IMethodRewriteRule
{
    private readonly IHeldDelegateTargetFinder _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var found = _targets.Find(body);
        if (found.Count == 0) return body;
        var instructions = body.Instructions.ToBuilder();
        foreach (var (read, target) in found)
        {
            var (operation, operand) = (body.Instructions[target].Operation, body.Instructions[target].Operand);
            instructions[read - 1] = instructions[read - 1] with { Operation = operation, Operand = operand };
            instructions[read] = instructions[read] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        }
        return body with { Instructions = instructions.ToImmutable() };
    }
}
