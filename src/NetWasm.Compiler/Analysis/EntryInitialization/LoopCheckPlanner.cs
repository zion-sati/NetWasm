// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

// A loop the method enters only by a branch to its header H from one block P outside the loop (the shape C#
// compilers give for and while loops), with no check before that branch yet:
// - where every path from H reaches one BeforeFieldInit type's access first (FirstStaticAccessFinder), P checks the type before
//   its branch, and the loop's accesses find it initialized, since P dominates them (InitializedStaticAccessProver);
// - else where H only computes its test (nothing observable, no static field) and branches into the body B on it, and
//   every path from B reaches one such type's access first, P runs a copy of the test before its branch: when the
//   loop would not run, it leaves where H would, so a loop that never runs never initializes the type, as at O0;
//   otherwise it checks the type and takes its branch to H, which tests again. The branch to H stays the loop's one
//   way in, the shape the loop passes after this one read, and the check before it dominates the loop. That shape is
//   C#'s: the body lies between P's branch and H, and H's test branches back into it, so H's fall-through leaves the
//   loop. H runs twice where the loop runs, so it must write nothing (RepeatableTestDecider).
internal sealed class LoopCheckPlanner(
    IStaticFieldOwnerReader owners,
    ITypeInitializationReader initializations,
    IRepeatableTestDecider tests,
    IInitializationCheckWriter checks) : ILoopCheckPlanner
{
    private readonly IStaticFieldOwnerReader _owners = owners ?? throw new ArgumentNullException(nameof(owners));
    private readonly ITypeInitializationReader _initializations = initializations ??
        throw new ArgumentNullException(nameof(initializations));
    private readonly IRepeatableTestDecider _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IInitializationCheckWriter _checks = checks ?? throw new ArgumentNullException(nameof(checks));

    public IReadOnlyDictionary<int, List<CilInstruction>> Plan(
        ControlFlowGraph graph, DepthFirstWalk walk, IReadOnlyList<CilInstruction?> first)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(first);
        var placed = new Dictionary<int, List<CilInstruction>>();
        var starts = graph.Blocks.ToDictionary(static block => block.Instructions[0].Offset, static block => block.Index);
        foreach (var header in walk.Retreating.Select(static edge => edge.To).Distinct())
        {
            // The method's caller enters its first block, which no block before it can stand in for.
            if (header == graph.Entry.Index) continue;
            var outside = graph.Predecessors[header].Where(block => !walk.Retreating.Contains((block, header))).ToArray();
            if (outside.Length != 1) continue;
            var preheader = graph.GetBlock(outside[0]).Instructions;
            var loop = graph.GetBlock(header).Instructions;
            if (preheader[^1] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var target } } jump ||
                target != loop[0].Offset ||
                preheader.Length >= 3 && preheader[^3].Operation == CilOperation.LoadStaticFieldAddress &&
                preheader[^2].Operation == CilOperation.Pop)
            {
                continue;
            }
            if (first[header] is { } access)
            {
                if (_initializations.Read(_owners.Read(access).Type) == TypeInitialization.OnAccess)
                {
                    placed[jump.Offset] = [.. _checks.Write(access), jump];
                }
                continue;
            }
            if (loop[^1] is not
                {
                    Operation: >= CilOperation.BranchIfTrue and <= CilOperation.BranchIfLessThanOrEqualUnsigned,
                    Operand: CilOperand.BranchTarget { Offset: var into }
                } test ||
                into <= jump.Offset || into >= loop[0].Offset || !starts.TryGetValue(into, out var body) ||
                !_tests.IsRepeatable(loop) ||
                first[body] is not { } bodyAccess ||
                _initializations.Read(_owners.Read(bodyAccess).Type) != TypeInitialization.OnAccess)
            {
                continue;
            }
            // The copy of H's test runs, then: not taken, leave where H falls through; taken, check and branch to H.
            placed[jump.Offset] =
            [
                .. loop.Take(loop.Length - 1),
                test with { Operand = RenumberedInstructions.Local(loop.Length + 1) },
                new(-1, -1, CilOperation.Branch, new CilOperand.BranchTarget(test.NextOffset)),
                .. _checks.Write(bodyAccess),
                jump,
            ];
        }
        return placed;
    }
}
