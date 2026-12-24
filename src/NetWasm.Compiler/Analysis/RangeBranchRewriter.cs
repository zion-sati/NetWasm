// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IRangeBranchRewriter
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A branch whose operands' ranges settle which way it goes pops them and
// jumps, or pops them and falls through, and the code it cut off goes, as a
// constant branch's does. Upstream guards its scalar fallbacks with
// `length < Vector128<T>.Count`, so inside one `while (length >= 8)` never
// runs: its body is dead code that would still be compiled, and the loop rules
// that come next would still rewrite it. Constant branch folding runs here
// whether or not a range settled a branch: inlining and scalar replacement leave
// constants only folding after them can decide, as an inlined array enumerator's
// bound is the length of an empty array. Threading goes first: a branch on a
// value each path to it decides, as an inlined CompareTo's result tested
// against zero, moves to those paths, where the folding then removes what is
// left of the join. Before it, a test of a three-way comparison a local holds,
// as an inlined CompareTo made selects leaves, branches on the values compared.
internal sealed class RangeBranchRewriter(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IIntegerRangeAnalysis ranges,
    IBranchDecider decider,
    IMethodRewriteRule orderings,
    IMethodRewriteRule threading,
    IMethodRewriteRule cutOff,
    bool enabled) : IRangeBranchRewriter
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IIntegerRangeAnalysis _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));
    private readonly IBranchDecider _decider = decider ?? throw new ArgumentNullException(nameof(decider));
    private readonly IMethodRewriteRule _orderings = orderings ?? throw new ArgumentNullException(nameof(orderings));
    private readonly IMethodRewriteRule _threading = threading ?? throw new ArgumentNullException(nameof(threading));
    private readonly IMethodRewriteRule _cutOff = cutOff ?? throw new ArgumentNullException(nameof(cutOff));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        body = _threading.Rewrite(_orderings.Rewrite(body));
        var branches = body.Instructions
            .Where(static instruction =>
                instruction.Operation is >= CilOperation.BranchIfTrue and <= CilOperation.BranchIfLessThanOrEqualUnsigned)
            .Select(static instruction => instruction.Offset)
            .ToHashSet();
        if (branches.Count == 0) return _cutOff.Rewrite(body);
        var operands = _ranges.StacksAt(_stacks.Validate(_graphs.Build(body)), branches);
        var replacements = new List<CilInstruction>[body.Instructions.Length];
        var changed = false;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            replacements[index] = [instruction];
            if (!operands.TryGetValue(instruction.Offset, out var stack) ||
                _decider.Decide(instruction.Operation, stack) is not { } taken)
            {
                continue;
            }
            var pops = instruction.Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse ? 1 : 2;
            replacements[index] = [.. Enumerable.Repeat(instruction with { Operation = CilOperation.Pop, Operand = new CilOperand.None() }, pops)];
            if (taken) replacements[index].Add(instruction with { Operation = CilOperation.Branch });
            changed = true;
        }
        return _cutOff.Rewrite(changed ? RenumberedInstructions.Splice(body, replacements) : body);
    }
}
