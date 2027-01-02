// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Loads the literal string a local holds in place of the local, so that a call folds that reads a literal inlining
// passed on: an inlined callee loads its parameter from the local the call stored the literal to
// (AppContext.GetData("name"), which looks the name up twice). Every store that reaches the load gives the same literal
// (KnownLengths). Only a body that stores a literal straight to a local is read.
internal sealed class LiteralLocalLoadRewriter(
    IControlFlowGraphBuilder graphs,
    IKnownLengthAnalyzer lengths) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IKnownLengthAnalyzer _lengths = lengths ?? throw new ArgumentNullException(nameof(lengths));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        HashSet<int>? holding = null;
        for (var index = 1; index < instructions.Length; index++)
        {
            if (instructions[index - 1].Operation == CilOperation.LoadString &&
                instructions[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index local })
            {
                (holding ??= []).Add(local.Value);
            }
        }
        if (holding is null) return body;
        KnownLengths? values = null;
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index loaded } ||
                !holding.Contains(loaded.Value))
            {
                continue;
            }
            values ??= _lengths.Analyze(body, _graphs.Build(body));
            if (values.LiteralPushedAt(index) is not { } literal) continue;
            rewritten ??= instructions.ToBuilder();
            rewritten[index] = instructions[index] with { Operation = CilOperation.LoadString, Operand = new CilOperand.UserString(literal) };
        }
        return rewritten is null ? body : body with { Instructions = rewritten.MoveToImmutable() };
    }
}
