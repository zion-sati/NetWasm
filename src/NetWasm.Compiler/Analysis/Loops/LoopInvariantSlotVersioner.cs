// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopInvariantSlotVersioner
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A loop whose accesses of a local or argument it never changes are checked on every iteration (LoopInvariantSlotPlanner)
// is copied behind a test of those slots ahead of it: where each holds a non-null reference or a non-zero address, the
// copy runs, and since the loop never stores them they hold it on every iteration, so no access through them can throw,
// in the copy or in the loop as written. Where one is null, the loop as written runs and throws where O0 does, after
// what the iterations before did; a loop that runs no iteration runs none either way, and the test itself only reads.
// The copy is the loop instruction for instruction, each reporting its own line, so it does what the loop does in the
// same order; it is spliced in for the jump into the loop, with the test before it, and the other ways into the
// condition go to the test as the jump did.
//
// The null-check proofs then prove the copy's accesses: the object proof learns each object slot from its test
// (`ld slot; brfalse`, one branch per slot) in the block only its non-null outcome enters, which dominates the copy; an
// address slot's loads in the copy are marked NonZeroAddress, which the address proof takes as non-null. Where the
// fallback names one (the method's loop twin), a failed test runs it in place of the loop as written; not where an
// object slot is stored past the loop, since the copy's way out then enters only blocks the test dominates, whose store
// would end what the object proof learned. A loop holding loops is copied only where the twin takes its original, so a
// nest is not held twice in the function; else the loops it holds are copied in their turn. A loop inside a copied one
// is not copied again. Loops in methods with protected regions, and a loop twin's, stay as they are.
//
// A loop the planner found element ranges for (LoopElementRangePlanner) tests them after its slots, its arrays among
// them, in one branch to the same failure; the copy marks each covered access's index (InBoundsIndex), which the bounds
// proof takes as within its array, and a covered access in a loop the loop holds rides along in the one copy.
internal sealed class LoopInvariantSlotVersioner(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    ILoopInvariantSlotPlanner planner,
    ILoopVersionFallback fallback,
    IVectorLoopMethodResolver methods,
    IMovedProofCarrier proofs,
    bool enabled) : ILoopInvariantSlotVersioner
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly ILoopInvariantSlotPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly ILoopVersionFallback _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
    private readonly IVectorLoopMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMovedProofCarrier _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !body.ExceptionRegions.IsEmpty || body.Method.LoopTwinOf is not null) return body;
        var controlFlow = _stacks.Validate(_graphs.Build(body));
        var loops = _planner.Plan(controlFlow);
        if (loops.IsEmpty) return body;

        var instructions = body.Instructions;
        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        var versioned = false;
        // Where the loops' instructions are in their copies, from the start of what replaces the jump.
        var copied = new List<(int Jump, IReadOnlyDictionary<int, int> Positions)>();
        var depth = Math.Max(1, body.MaxStack);
        // Enclosing loops before the loops they hold; loops nest or keep apart.
        var copiedThrough = -1;
        foreach (var loop in loops.OrderBy(static loop => loop.Head).ThenByDescending(static loop => loop.Back))
        {
            var jump = loop.Head - 1;
            if (loop.Head <= copiedThrough ||
                !controlFlow.InstructionEntryStacks.TryGetValue(instructions[jump].Offset, out var stack) || !stack.IsEmpty)
            {
                continue;
            }
            var twin = loop.Slots.Any(static slot => slot.StoredPast) ? [] : _fallback.Fallback(body, jump, loop.Entries);
            if (loop.Nested && twin.IsEmpty) continue;
            (replacements[jump], var positions) = Versioned(body, loop, twin);
            copied.Add((jump, positions));
            // A mark pushes the array over the index it marks.
            if (loop.Ranges is { } ranges) depth = Math.Max(depth, Math.Max(ranges.Stack, body.MaxStack + 1));
            var entry = new CilOperand.BranchTarget(instructions[jump].Offset);
            foreach (var source in loop.Entries) replacements[source] = [instructions[source] with { Operand = entry }];
            copiedThrough = loop.Back;
            versioned = true;
        }
        if (!versioned) return body;
        var starts = new int[replacements.Length];
        for (var index = 1; index < starts.Length; index++) starts[index] = starts[index - 1] + replacements[index - 1].Count;
        var spliced = RenumberedInstructions.Splice(body, replacements) with
        {
            // A test pushes one slot; a fallback to the twin pushes every argument.
            MaxStack = Math.Max(depth, body.Method.WasmParameterTypes.Length),
        };
        return _proofs.Carry(body, new(spliced,
        [
            .. Enumerable.Range(0, starts.Length).Where(index => replacements[index].Count == 1).Select(index => (index, starts[index])),
            .. copied.SelectMany(loop => loop.Positions.Select(place => (place.Key, starts[loop.Jump] + place.Value))),
        ]));
    }

    // The tests, the copy and the way out of it past the loop, then what a failed test runs; and where in it the loop's
    // instructions are.
    private (List<CilInstruction> Code, IReadOnlyDictionary<int, int> Positions) Versioned(CilMethodBody body, InvariantSlotLoop loop, ImmutableArray<CilInstruction> twin)
    {
        var instructions = body.Instructions;
        var list = new List<CilInstruction>();
        // A copy of a lowered runtime-async method's suspension return is one too (CilInstruction.Suspends).
        void Add(CilOperation operation, CilOperand operand, int? line = null, CilInstruction? copied = null) =>
            list.Add(new CilInstruction(0, 1, operation, operand)
            {
                SequencePointOffset = line,
                CallSite = copied?.CallSite ?? 0,
                InlinedFrom = copied?.InlinedFrom,
                Suspends = copied?.Suspends ?? false,
            });
        var failure = new CilOperand.BranchTarget(int.MinValue);
        foreach (var slot in loop.Slots)
        {
            Add(slot.IsArgument ? CilOperation.LoadArgument : CilOperation.LoadLocal, new CilOperand.Index(slot.Index));
            Add(CilOperation.BranchIfFalse, failure);
        }
        // The element ranges' test, once every array it reads is known not null.
        var rangeMarks = loop.Ranges?.Marks ?? ImmutableDictionary<int, ImmutableArray<CilInstruction>>.Empty;
        if (loop.Ranges is { } ranges)
        {
            foreach (var instruction in ranges.Failure) Add(instruction.Operation, instruction.Operand);
            Add(CilOperation.BranchIfTrue, failure);
        }
        var marks = loop.Slots
            .Where(static slot => slot.Element is not null)
            .ToDictionary(
                static slot => (slot.IsArgument, slot.Index),
                slot => new CilOperand.MethodInstance(_methods.Resolve(VectorLoopMethod.NonZeroAddress, slot.Element!)));
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        // Where each of the loop's instructions lands in the copy, the jump into it and the tests before it.
        var positions = new Dictionary<int, int>();
        var position = list.Count + 1;
        for (var index = loop.Head; index <= loop.Back; index++)
        {
            positions[index] = position;
            position += (Mark(instructions[index], marks) is null ? 1 : 2) +
                (rangeMarks.TryGetValue(index, out var following) ? following.Length : 0);
        }
        Add(CilOperation.Branch, RenumberedInstructions.Local(positions[loop.Condition]));
        for (var index = loop.Head; index <= loop.Back; index++)
        {
            var instruction = instructions[index];
            var operand = instruction.Operand is CilOperand.BranchTarget { Offset: var target } &&
                indices[target] is var destination && destination >= loop.Head && destination <= loop.Back
                    ? RenumberedInstructions.Local(positions[destination])
                    : instruction.Operand;
            Add(instruction.Operation, operand, instruction.LineOffset, instruction);
            if (Mark(instruction, marks) is { } mark) Add(CilOperation.Call, mark, instruction.LineOffset);
            if (rangeMarks.TryGetValue(index, out var indexMark))
            {
                foreach (var marking in indexMark) Add(marking.Operation, marking.Operand, marking.LineOffset);
            }
        }
        // A loop left past its branch back carries on after it.
        if (instructions[loop.Back].Operation != CilOperation.Branch)
        {
            Add(CilOperation.Branch, new CilOperand.BranchTarget(instructions[loop.Back].NextOffset));
        }
        // A failed test runs the loop as written, or what the fallback runs in its place (the method's twin).
        var original = list.Count;
        if (twin.IsEmpty) list.Add(instructions[loop.Head - 1]);
        else list.AddRange(twin);
        for (var index = 0; index < original; index++)
        {
            if (ReferenceEquals(list[index].Operand, failure))
            {
                list[index] = list[index] with { Operand = RenumberedInstructions.Local(original) };
            }
        }
        return (list, positions);
    }

    // The mark a copied load of an address slot takes.
    private static CilOperand.MethodInstance? Mark(CilInstruction instruction, Dictionary<(bool, int), CilOperand.MethodInstance> marks) =>
        instruction switch
        {
            { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }
                when marks.TryGetValue((false, local), out var mark) => mark,
            { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } }
                when marks.TryGetValue((true, argument), out var mark) => mark,
            _ => null,
        };
}
