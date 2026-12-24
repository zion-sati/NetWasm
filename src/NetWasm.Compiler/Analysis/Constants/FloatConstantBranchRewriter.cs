// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A comparison or two-operand branch of two floating constants decides when the method is compiled, as one of int32
// constants does (ConstantBranchRewriter). A constant is what the reader knows an instruction pushes: an ldc.r4 or
// ldc.r8, or a load of a float32 or float64 local or argument every path into the load stored the same one to
// (ConstantValueFlow), as `double debug = 0;` and later `if (debug != 0)` are. The two operands are the two
// instructions just before the comparison, in its block, so they are what it reads; the decider says whether it holds.
// A decided branch jumps or falls through; a comparison pushes its 0 or 1, which ConstantBranchRewriter folds next.
internal sealed class FloatConstantBranchRewriter(
    IControlFlowGraphBuilder graphs,
    IConstantValueFlow flow,
    IFloatingConstantReader constants,
    IComparisonOperationDecider<double> comparisons) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IConstantValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly IFloatingConstantReader _constants = constants ?? throw new ArgumentNullException(nameof(constants));
    private readonly IComparisonOperationDecider<double> _comparisons =
        comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);

        // A local holds a floating constant only where the body pushes one, so a body without ldc.r4 or ldc.r8 has none.
        if (!body.Instructions.Any(static instruction => instruction.Operation is CilOperation.LoadFloat32 or
            CilOperation.LoadFloat64))
        {
            return body;
        }
        var graph = _graphs.Build(body);
        var facts = _flow.Solve(graph);
        var rewritten = body.Instructions.ToDictionary(static instruction => instruction.Offset);
        var changed = false;
        foreach (var block in graph.Blocks)
        {
            var code = block.Instructions;
            for (var at = 2; at < code.Length; at++)
            {
                if (_constants.Read(code[at - 2], facts) is not { } left || _constants.Read(code[at - 1], facts) is not { } right ||
                    _comparisons.Decide(code[at].Operation, left, right) is not { } result)
                {
                    continue;
                }
                rewritten[code[at - 2].Offset] = Nop(code[at - 2]);
                rewritten[code[at - 1].Offset] = Nop(code[at - 1]);
                rewritten[code[at].Offset] = code[at].Operand is CilOperand.BranchTarget
                    ? result ? code[at] with { Operation = CilOperation.Branch } : Nop(code[at])
                    : code[at] with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(result ? 1 : 0) };
                changed = true;
            }
        }
        return changed ? body with { Instructions = [.. body.Instructions.Select(instruction => rewritten[instruction.Offset])] } : body;
    }

    private static CilInstruction Nop(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
}
