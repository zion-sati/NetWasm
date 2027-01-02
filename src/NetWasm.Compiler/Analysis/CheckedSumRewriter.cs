// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A checked sum or difference that fits whatever its operands hold is a plain one, which goes where nothing reads it.
// IntegerCheckEliminator only drops the check, once no rule rewrites the method any more.
internal sealed class CheckedSumRewriter(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IIntegerRangeAnalysis ranges) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IIntegerRangeAnalysis _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var sums = body.Instructions.Where(static instruction => Plain(instruction.Operation) is not null).ToDictionary(static sum => sum.Offset);
        if (sums.Count == 0) return body;
        var graph = _stacks.Validate(_graphs.Build(body));
        var fitting = _ranges.StacksAt(graph, sums.Keys.ToHashSet())
            .Where(sum => graph.InstructionEntryStacks[sum.Key][^2..] is [var kind, var other] && kind == other &&
                IntegerRange.Of(kind) is { } width && sum.Value[^2] is { } left && sum.Value[^1] is { } right &&
                IntegerRangeArithmetic.Exact(sums[sum.Key].Operation, left, right)!.Value.Within(width))
            .Select(static sum => sum.Key).ToHashSet();
        return fitting.Count == 0
            ? body
            : body with
            {
                Instructions = [.. body.Instructions.Select(instruction => fitting.Contains(instruction.Offset)
                    ? instruction with { Operation = Plain(instruction.Operation)!.Value }
                    : instruction)],
            };
    }

    private static CilOperation? Plain(CilOperation operation) => operation switch
    {
        CilOperation.AddChecked => CilOperation.Add,
        CilOperation.SubtractChecked => CilOperation.Subtract,
        _ => null,
    };
}
