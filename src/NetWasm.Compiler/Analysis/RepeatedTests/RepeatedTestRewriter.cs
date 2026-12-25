// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RepeatedTests;

// `if ((uint)i < (uint)span.Length) span[i] = x` tests the index twice once the indexer is inlined, and so does an
// enumerator's MoveNext before its Current. A branch on values an earlier branch tested, with nothing between them that
// stores to one, goes the way the earlier one decided: it pops its operands, and jumps or falls through. The earlier
// branch is the only way in, through blocks each entered only from the one before.
internal sealed class RepeatedTestRewriter(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IBlockTestReader tests,
    ITestImplication implication,
    IWrittenSlotFinder written,
    IAddressTakenVariableFinder addressTaken) : IMethodRewriteRule
{
    // The blocks between two tests: a repeated bounds check follows its guard closely.
    internal const int MaximumDistance = 8;

    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IBlockTestReader _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly ITestImplication _implication = implication ?? throw new ArgumentNullException(nameof(implication));
    private readonly IWrittenSlotFinder _written = written ?? throw new ArgumentNullException(nameof(written));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var graph = _graphs.Build(body);
        var tests = _tests.Read(_stacks.Validate(graph));
        if (tests.Count < 2) return body;
        var search = new Search(graph, tests, _addressTaken.Find(body.Instructions), []);
        List<CilInstruction>[]? replacements = null;
        foreach (var (block, test) in tests)
        {
            if (Decided(search, block, test) is not { } taken) continue;
            replacements ??= [.. body.Instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            var branch = body.Instructions[test.Branch];
            replacements[test.Branch] =
                [.. test.Loads.Select(_ => branch with { Operation = CilOperation.Pop, Operand = new CilOperand.None() })];
            if (taken) replacements[test.Branch].Add(branch with { Operation = CilOperation.Branch });
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }

    // The way the block's branch goes when an earlier test of its values decides it.
    private bool? Decided(Search search, int block, BlockTest test)
    {
        var slots = test.Loads
            .Where(static load => load.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument)
            .Select(static load => (load.Operation == CilOperation.LoadArgument, ((CilOperand.Index)load.Operand).Value))
            .ToArray();
        if (slots.Any(search.Addressed.Contains)) return null;
        for (var (current, distance) = (block, 0); distance < MaximumDistance; distance++)
        {
            if (slots.Any(Written(search, current).Contains) || search.Graph.SolePredecessor(current) is not { } earlier) return null;
            if (search.Tests.TryGetValue(earlier, out var known) && SameLoads(known, test) &&
                search.Graph.GetConditionalTargets(earlier) is var (whenTaken, otherwise) && whenTaken != otherwise &&
                _implication.Decide(known.Order, whenTaken == current, test.Order) is { } taken)
            {
                return taken;
            }
            current = earlier;
        }
        return null;
    }

    private static bool SameLoads(BlockTest one, BlockTest other) =>
        one.Loads.Select(static load => (load.Operation, load.Operand))
            .SequenceEqual(other.Loads.Select(static load => (load.Operation, load.Operand)));

    // What a block stores to, found once however many tests look back through it.
    private HashSet<(bool Argument, int Index)> Written(Search search, int block)
    {
        if (!search.Written.TryGetValue(block, out var slots))
        {
            var code = search.Graph.GetBlock(block).Instructions;
            search.Written[block] = slots = _written.Find(code, 0, code.Length - 1);
        }
        return slots;
    }

    private sealed record Search(
        ControlFlowGraph Graph,
        IReadOnlyDictionary<int, BlockTest> Tests,
        HashSet<(bool Argument, int Index)> Addressed,
        Dictionary<int, HashSet<(bool Argument, int Index)>> Written);
}
