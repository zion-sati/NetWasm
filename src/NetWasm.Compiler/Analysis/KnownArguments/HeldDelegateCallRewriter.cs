// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// A call of Invoke on a delegate a local holds calls the delegate's method, with the target loaded from the delegate first
// when the method takes it.
internal sealed class HeldDelegateCallRewriter(IHeldDelegateCallFinder calls) : IMethodRewriteRule
{
    private readonly IHeldDelegateCallFinder _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var calls = _calls.Find(body);
        if (calls.IsEmpty) return body;

        var replaced = new Dictionary<int, List<CilInstruction>>();
        foreach (var (load, call, direct) in calls)
        {
            replaced[load] = Target(body.Instructions[load], direct);
            replaced[call] =
                [body.Instructions[call] with { Operation = CilOperation.Call, Operand = new CilOperand.MethodInstance(direct.Method) }];
        }
        return RenumberedInstructions.Splice(body, [.. body.Instructions.Select((instruction, index) =>
            replaced.TryGetValue(index, out var instructions) ? instructions : [instruction])]);
    }

    // What the method takes before Invoke's arguments, in place of the delegate.
    private static List<CilInstruction> Target(CilInstruction load, KnownDelegateCall direct)
    {
        if (direct.Target is not { } target)
        {
            return [load with { Operation = CilOperation.Nop, Operand = new CilOperand.None() }];
        }
        if (!direct.ReadsTarget) return [load with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() }];
        var field = load with { Operation = CilOperation.LoadField, Operand = new CilOperand.Entity(target) };
        return direct.Unboxed is { } type
            ? [load, field, load with { Operation = CilOperation.Unbox, Operand = new CilOperand.TypeIdentity(type) }]
            : [load, field];
    }
}
