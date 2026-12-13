// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A test of a three-way comparison's result tests the values compared, as .NET's JIT threads such a test through the
// constants CompareTo returns and Cranelift folds `(x <=> y) == 0` to `x == y`. Inlined CompareTo leaves such a
// comparison (the readers find each shape: select chains, differences), which its caller tests: SpanHelpers.BinarySearch's
// `if (c == 0) return i; else if (c > 0) lo = i + 1; else hi = i - 1;`, `a.CompareTo(b) < 0`, `c == 0 ? p : q`. A
// three-way comparison of two integers takes a value for each ordering of them, so a test of it against a constant
// passes for a set of orderings, which one comparison of the two values tests: `x == y`, then `x > y`. A sign-only
// comparison holds some value of that ordering's sign, so only a test against zero does. A test is a branch on the value
// or on it against a constant, a comparison of it with a constant, or a select on it. A comparison the test reads
// straight off the stack goes; one a local holds stays for any other read of the local, and a local only tests read is
// left stored and unread.
//
// The local holds the comparison at a test when its one store reaches the test (ahead of it in its block, or in a block
// dominating it) and nothing else stores to it or takes its address. The values compared are those at the store when
// each is a local or an argument nothing takes the address of, whose every store is ahead of the comparison in its block
// or in the entry block, as a narrow argument's narrowing at entry is: the comparison's block dominates the test, so
// every path from such a store to the test runs the comparison again. A body with protected regions is left alone, as a
// path through a handler is not an edge the dominators see. Floating-point values are left alone too: NaN is a fourth
// ordering.
internal sealed class ThreeWayCompareTestFolder(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IControlFlowDominanceAnalyzer dominance,
    IReadOnlyList<IThreeWayComparisonReader> readers) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly IReadOnlyList<IThreeWayComparisonReader> _readers = readers ?? throw new ArgumentNullException(nameof(readers));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        // The proofs are keyed by instruction offset, which the rewrite renumbers.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null || !body.ExceptionRegions.IsEmpty)
        {
            return body;
        }
        // The comparisons by the instruction each ends at: a body without one needs no analysis.
        ValidatedControlFlowGraph? analyzed = null;
        ValidatedControlFlowGraph Validated() => analyzed ??= _stacks.Validate(_graphs.Build(body));
        var parsed = new Dictionary<int, ThreeWayComparison>();
        foreach (var reader in _readers)
        {
            foreach (var (end, comparison) in reader.Read(instructions, Validated))
            {
                parsed.Add(end, comparison);
            }
        }
        if (parsed.Count == 0)
        {
            return body;
        }
        var validated = Validated();
        var graph = validated.Graph;
        var blocks = new int[instructions.Length];
        var indices = instructions.Select(static (instruction, index) => (instruction.Offset, index))
            .ToDictionary(static pair => pair.Offset, static pair => pair.index);
        foreach (var block in graph.Blocks)
        {
            foreach (var instruction in block.Instructions)
            {
                blocks[indices[instruction.Offset]] = block.Index;
            }
        }
        // Those control enters only at their first instruction, comparing integers.
        var chains = parsed
            .Where(pair => blocks[pair.Value.Start] == blocks[pair.Key] &&
                ComparesIntegers(pair.Value, validated.InstructionEntryStacks))
            .ToDictionary(static pair => pair.Key, static pair => pair.Value);
        // The locals holding a chain, with the store.
        var slots = Slots.Of(instructions);
        var entry = graph.Entry.Index;
        var held = new Dictionary<int, (ThreeWayComparison Chain, int Store)>();
        foreach (var (end, chain) in chains)
        {
            if (instructions[end + 1] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } &&
                blocks[end + 1] == blocks[end] && slots.StoredOnce(local) &&
                Holds(slots, blocks, entry, chain.Left, chain.Start) && Holds(slots, blocks, entry, chain.Right, chain.Start))
            {
                held.Add(local, (chain, end + 1));
            }
        }
        // Only a test of a local asks whether a store reaches it. Code control never reaches has no dominators.
        var dominators = held.Count == 0 ? null : _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        bool Reaches(int store, int test) => blocks[store] == blocks[test]
            ? store < test
            : dominators!.TryGetValue(blocks[test], out var reaching) && reaching.Contains(blocks[store]);
        var replacements = new List<CilInstruction>?[instructions.Length];
        var changed = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            (int Start, ThreeWayComparison Chain)? source = instructions[index] switch
            {
                _ when chains.TryGetValue(index, out var chain) => (chain.Start, chain),
                { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }
                    when held.TryGetValue(local, out var holding) && Reaches(holding.Store, index) => (index, holding.Chain),
                _ => null,
            };
            // No chain takes in a test: a branch ends it, a constant is no load to compare, and a select on a chain or a
            // local has no comparison for its condition.
            if (source is not { } value || Test.Read(instructions, blocks, index + 1) is not { } test ||
                value.Chain.SignOnly && test.Against != 0)
            {
                continue;
            }
            replacements[value.Start] = test.Decided(value.Chain, instructions[value.Start]);
            for (var position = value.Start + 1; position <= test.Last; position++)
            {
                replacements[position] = [];
            }
            index = test.Last;
            changed = true;
        }
        if (!changed)
        {
            return body;
        }
        for (var index = 0; index < instructions.Length; index++)
        {
            replacements[index] ??= [instructions[index]];
        }
        // A test of one value becomes a test of two.
        return RenumberedInstructions.Splice(body, replacements!) with { MaxStack = checked(body.MaxStack + 1) };
    }

    // Whether every comparison compares two integers of one kind: floating-point values have a fourth ordering, NaN.
    // Code control never reaches has no stacks.
    private static bool ComparesIntegers(
        ThreeWayComparison comparison,
        ImmutableDictionary<int, ImmutableArray<CliValueKind>> entryStacks) =>
        comparison.Comparisons.All(instruction => entryStacks.TryGetValue(instruction.Offset, out var entry) &&
            entry[^1] == entry[^2] && entry[^1] is (CliValueKind.I4 or CliValueKind.I8 or CliValueKind.NativeInt));

    // Whether the value load reads in the chain from start is the one it reads wherever the chain's store reaches: a
    // local or an argument nothing takes the address of, whose every store is ahead of the chain in its block or in the
    // entry block (ahead of the chain there too, when the chain is in it).
    private static bool Holds(Slots slots, int[] blocks, int entry, CilInstruction load, int start)
    {
        var argument = load.Operation == CilOperation.LoadArgument;
        var index = ((CilOperand.Index)load.Operand).Value;
        return !slots.Addressed(argument, index) && slots.StoresOf(argument, index).All(store =>
            (blocks[store] == blocks[start] && store < start) || (blocks[store] == entry && blocks[start] != entry));
    }

    // Where the method stores to its locals and arguments, and which of them it takes the address of.
    private sealed record Slots(
        Dictionary<int, List<int>> LocalStores,
        HashSet<int> AddressedLocals,
        Dictionary<int, List<int>> ArgumentStores,
        HashSet<int> AddressedArguments)
    {
        public static Slots Of(ImmutableArray<CilInstruction> instructions)
        {
            var slots = new Slots([], [], [], []);
            for (var index = 0; index < instructions.Length; index++)
            {
                var instruction = instructions[index];
                if (instruction.Operand is not CilOperand.Index { Value: var slot })
                {
                    continue;
                }
                switch (instruction.Operation)
                {
                    case CilOperation.StoreLocal:
                        Add(slots.LocalStores, slot, index);
                        break;
                    case CilOperation.LoadLocalAddress:
                        slots.AddressedLocals.Add(slot);
                        break;
                    case CilOperation.StoreArgument:
                        Add(slots.ArgumentStores, slot, index);
                        break;
                    case CilOperation.LoadArgumentAddress:
                        slots.AddressedArguments.Add(slot);
                        break;
                }
            }
            return slots;
        }

        // Whether a local is stored at one instruction and its address is never taken.
        public bool StoredOnce(int local) =>
            LocalStores.TryGetValue(local, out var stores) && stores.Count == 1 && !AddressedLocals.Contains(local);

        public bool Addressed(bool argument, int index) => (argument ? AddressedArguments : AddressedLocals).Contains(index);

        public List<int> StoresOf(bool argument, int index) =>
            (argument ? ArgumentStores : LocalStores).TryGetValue(index, out var stores) ? stores : [];

        private static void Add(Dictionary<int, List<int>> stores, int slot, int index)
        {
            if (!stores.TryGetValue(slot, out var at))
            {
                stores.Add(slot, at = []);
            }
            at.Add(index);
        }
    }

    // A test of a value, from the instruction after it to Last: a branch on it, a select on it, or a branch on it or a
    // comparison of it against the constant Against.
    private sealed record Test(int Last, int Against, CilInstruction Use)
    {
        // A body never ends in a value, so the instructions after one and after a constant exist.
        public static Test? Read(ImmutableArray<CilInstruction> instructions, int[] blocks, int first)
        {
            if (blocks[first] != blocks[first - 1])
            {
                return null;
            }
            if (instructions[first].Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or CilOperation.Select)
            {
                return new(first, 0, instructions[first]);
            }
            return instructions[first] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var constant } } &&
                blocks[first + 1] == blocks[first] && TestsAgainst(instructions[first + 1].Operation)
                ? new(first + 1, constant, instructions[first + 1])
                : null;
        }

        // What the test becomes for the chain, from source: one branch on the chain's values the test's orderings take,
        // or their comparison, negated where it holds for the other orderings.
        public List<CilInstruction> Decided(ThreeWayComparison chain, CilInstruction source)
        {
            var less = Taken(chain.Values[0]);
            var equal = Taken(chain.Values[1]);
            var greater = Taken(chain.Values[2]);
            var branch = Use.Operand is CilOperand.BranchTarget;
            List<CilInstruction> decided;
            // A test every ordering takes is a jump or 1; one none takes, nothing, where a branch to the test may still
            // land, or 0.
            if (less == equal && equal == greater)
            {
                decided = [branch
                    ? less
                        ? source with { Operation = CilOperation.Branch, Operand = Use.Operand }
                        : source with { Operation = CilOperation.Nop, Operand = new CilOperand.None() }
                    : source with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(less ? 1 : 0) }];
            }
            else if (branch)
            {
                decided =
                [
                    source with { Operation = chain.Left.Operation, Operand = chain.Left.Operand },
                    source with { Operation = chain.Right.Operation, Operand = chain.Right.Operand },
                    source with
                    {
                        Operation = (less, equal, greater) switch
                        {
                            (true, false, false) => chain.Unsigned ? CilOperation.BranchIfLessThanUnsigned : CilOperation.BranchIfLessThanSigned,
                            (false, true, false) => CilOperation.BranchIfEqual,
                            (false, false, true) => chain.Unsigned ? CilOperation.BranchIfGreaterThanUnsigned : CilOperation.BranchIfGreaterThanSigned,
                            (true, true, false) => chain.Unsigned ? CilOperation.BranchIfLessThanOrEqualUnsigned : CilOperation.BranchIfLessThanOrEqualSigned,
                            (false, true, true) => chain.Unsigned ? CilOperation.BranchIfGreaterThanOrEqualUnsigned : CilOperation.BranchIfGreaterThanOrEqualSigned,
                            _ => CilOperation.BranchIfNotEqual,
                        },
                        Operand = Use.Operand,
                    },
                ];
            }
            else
            {
                // The one ordering that passes, or the one that fails when two pass.
                var negated = (less ? 1 : 0) + (equal ? 1 : 0) + (greater ? 1 : 0) == 2;
                decided =
                [
                    source with { Operation = chain.Left.Operation, Operand = chain.Left.Operand },
                    source with { Operation = chain.Right.Operation, Operand = chain.Right.Operand },
                    source with
                    {
                        Operation = (less != negated, equal != negated) switch
                        {
                            (true, _) => chain.Unsigned ? CilOperation.CompareLessThanUnsigned : CilOperation.CompareLessThanSigned,
                            (_, true) => CilOperation.CompareEqual,
                            _ => chain.Unsigned ? CilOperation.CompareGreaterThanUnsigned : CilOperation.CompareGreaterThanSigned,
                        },
                        Operand = new CilOperand.None(),
                    },
                ];
                if (negated)
                {
                    decided.Add(source with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(0) });
                    decided.Add(source with { Operation = CilOperation.CompareEqual, Operand = new CilOperand.None() });
                }
            }
            if (Use.Operation == CilOperation.Select)
            {
                decided.Add(Use);
            }
            return decided;
        }

        private bool Taken(int value) => Use.Operation switch
        {
            CilOperation.BranchIfTrue or CilOperation.Select => value != 0,
            CilOperation.BranchIfFalse => value == 0,
            CilOperation.BranchIfEqual or CilOperation.CompareEqual => value == Against,
            CilOperation.BranchIfNotEqual => value != Against,
            CilOperation.BranchIfGreaterThanSigned or CilOperation.CompareGreaterThanSigned => value > Against,
            CilOperation.BranchIfGreaterThanOrEqualSigned => value >= Against,
            CilOperation.BranchIfLessThanSigned or CilOperation.CompareLessThanSigned => value < Against,
            CilOperation.BranchIfLessThanOrEqualSigned => value <= Against,
            CilOperation.BranchIfGreaterThanUnsigned or CilOperation.CompareGreaterThanUnsigned => (uint)value > (uint)Against,
            CilOperation.BranchIfGreaterThanOrEqualUnsigned => (uint)value >= (uint)Against,
            CilOperation.BranchIfLessThanUnsigned or CilOperation.CompareLessThanUnsigned => (uint)value < (uint)Against,
            _ => (uint)value <= (uint)Against,
        };

        // A branch on, or comparison of, a value against a constant.
        private static bool TestsAgainst(CilOperation operation) =>
            operation is CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or
                CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
                CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanOrEqualSigned or
                CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
                CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualUnsigned or
                CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
                CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned;
    }
}
