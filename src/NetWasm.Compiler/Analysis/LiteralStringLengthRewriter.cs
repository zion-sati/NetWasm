// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A literal's String.Length is the literal's length, which .NET's JIT folds where it reads it
// (NI_System_String_get_Length on a string constant). Inlining passes a literal on through parameters, as
// `"&#x0".AsSpan().TryCopyTo(destination)` passes it to AsSpan, which reads its length into the span, so the length a
// copy of the span's chars takes was a load from the string: the copy (cpblk where the target inlines small blocks,
// KnownLengthMemmoveRewriter) then tested its size at run time, more than twenty instructions to copy four chars. As the
// constant, the copy folds to its own size. The literal reaches the read directly or through a local that every store
// reaching the load gives it (KnownLengths). The read's receiver is the instruction right before it in the same block,
// the literal or the load of such a local, which becomes a nop, and the read the constant: a literal is never null, so
// the read never throws.
internal sealed class LiteralStringLengthRewriter(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    ICalledMethodResolver calledMethods,
    IReachingStores localStores) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IReachingStores _localStores = localStores ?? throw new ArgumentNullException(nameof(localStores));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        List<int>? reads = null;
        for (var index = 1; index < instructions.Length; index++)
        {
            if (instructions[index - 1].Operation is CilOperation.LoadString or CilOperation.LoadLocal &&
                KnownLengths.IsStringLength(_calledMethods, instructions[index]))
            {
                (reads ??= []).Add(index);
            }
        }
        if (reads is null)
        {
            return body;
        }
        var graph = _graphs.Build(body);
        var starts = graph.Blocks.Select(static block => block.StartOffset).ToHashSet();
        var values = KnownLengths.Of(body, graph, _stacks, _localStores, _calledMethods);
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        foreach (var read in reads)
        {
            if (starts.Contains(instructions[read].Offset) || values.LiteralOnTopAt(read) is not { } literal)
            {
                continue;
            }
            rewritten ??= instructions.ToBuilder();
            rewritten[read - 1] = instructions[read - 1] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            rewritten[read] = instructions[read] with
            {
                Operation = CilOperation.LoadInt32,
                Operand = new CilOperand.ConstantI4(literal.Length),
            };
        }
        return rewritten is null ? body : body with { Instructions = rewritten.MoveToImmutable() };
    }
}
