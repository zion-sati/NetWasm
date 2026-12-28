// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

// Reads a local that keeps the same distance to another as that other one. Its stores are then read by nothing and go, with
// what they read: a loop that counted twice counts once. A local gone may be what kept another.
internal sealed class DerivedLocalRewriter(ILocalMethodReader methods, IDerivedLocalFinder derived, IReadOnlyList<IMethodRewriteRule> unreadCode) : IMethodRewriteRule
{
    private readonly ILocalMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IDerivedLocalFinder _derived = derived ?? throw new ArgumentNullException(nameof(derived));
    private readonly IReadOnlyList<IMethodRewriteRule> _unreadCode = unreadCode ?? throw new ArgumentNullException(nameof(unreadCode));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // Each round leaves a local without loads, which no later one brings back.
        while (_derived.Find(_methods.Read(body)) is { Count: > 0 } loads)
        {
            body = RenumberedInstructions.Splice(body, [.. body.Instructions.Select(instruction =>
                loads.TryGetValue(instruction.Offset, out var load) ? Code(instruction, load) : [instruction])]) with
            {
                // An addition's number lies on top of what the load it replaces pushed.
                MaxStack = body.MaxStack + (loads.Values.Any(Adds) ? 1 : 0),
            };
            foreach (var rule in _unreadCode) body = rule.Rewrite(body);
        }
        return body;
    }

    private static bool Adds(DerivedLoad load) => load is { Source: not null, Added: not 0 };

    private static List<CilInstruction> Code(CilInstruction load, DerivedLoad derived)
    {
        var added = load with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(derived.Added) };
        if (derived.Source is not { } source) return [added];
        var read = load with { Operand = new CilOperand.Index(source) };
        return Adds(derived) ? [read, added, load with { Operation = CilOperation.Add, Operand = new CilOperand.None() }] : [read];
    }
}
