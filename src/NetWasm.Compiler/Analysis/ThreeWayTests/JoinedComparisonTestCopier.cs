// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ThreeWayTests;

// A comparison by two keys, `c != 0 ? c : a.Key.CompareTo(b.Key)`, leaves each CompareTo's result to one test where the two
// ways meet. Each way that jumps there gets the test itself:
//   select; br J             J: K; b<cc> T      select; K; b<cc> T; br past J's test
// so it stands right after the comparison, where ThreeWayCompareTestFolder makes it one of the two values compared. A test
// at a loop's header stays the only one: a way past it would enter the loop a second time. So does every test of a body with
// protected regions, which that folder leaves alone.
internal sealed class JoinedComparisonTestCopier(
    IControlFlowGraphBuilder graphs,
    IBlockWalker walker,
    IComparisonResultLocalFinder results) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IBlockWalker _walker = walker ?? throw new ArgumentNullException(nameof(walker));
    private readonly IComparisonResultLocalFinder _results = results ?? throw new ArgumentNullException(nameof(results));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // The proofs are keyed by instruction offset, which the rewrite renumbers.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null || !body.ExceptionRegions.IsEmpty) return body;
        var instructions = body.Instructions;
        var jumps = Enumerable.Range(1, Math.Max(instructions.Length - 1, 0))
            .Where(index => instructions[index].Operation == CilOperation.Branch &&
                instructions[index - 1].Operation is CilOperation.Select or CilOperation.LoadLocal)
            .ToArray();
        if (jumps.Length == 0) return body;
        var positions = InstructionSpans.Indices(body);
        jumps = [.. jumps.Where(index => IsTest(instructions, positions[Target(instructions[index])]))];
        if (jumps.Length == 0) return body;
        var locals = _results.Find(instructions);
        jumps = [.. jumps.Where(index => instructions[index - 1].Operand is not CilOperand.Index { Value: var local } || locals.Contains(local))];
        if (jumps.Length == 0) return body;
        var graph = _graphs.Build(body);
        var headers = _walker.Walk(graph, [graph.Entry.Index]).BackEdges.Select(edge => graph.Blocks[edge.To].StartOffset).ToHashSet();
        jumps = [.. jumps.Where(index => !headers.Contains(Target(instructions[index])))];
        if (jumps.Length == 0) return body;
        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        foreach (var index in jumps)
        {
            var jump = instructions[index];
            var test = positions[Target(jump)];
            replacements[index] =
            [
                jump with { Operation = instructions[test].Operation, Operand = instructions[test].Operand },
                jump with { Operation = instructions[test + 1].Operation, Operand = instructions[test + 1].Operand },
                jump with { Operand = new CilOperand.BranchTarget(instructions[test + 1].NextOffset) },
            ];
        }
        return RenumberedInstructions.Splice(body, replacements);
    }

    // A value waits on the stack where the branch goes, so the constant there is not the body's last instruction.
    private static bool IsTest(ImmutableArray<CilInstruction> instructions, int index) =>
        instructions[index].Operation == CilOperation.LoadInt32 &&
        instructions[index + 1].Operation is >= CilOperation.BranchIfEqual and <= CilOperation.BranchIfLessThanOrEqualUnsigned;

    private static int Target(CilInstruction branch) => ((CilOperand.BranchTarget)branch.Operand).Offset;
}
