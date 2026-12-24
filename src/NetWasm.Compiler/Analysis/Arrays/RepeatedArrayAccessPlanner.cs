// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IRepeatedArrayAccessPlanner
{
    RepeatedArrayAccessPlan Plan(ValidatedControlFlowGraph controlFlow);
}

// Checked: the same array and index were accessed earlier in the block, so
// both checks passed. NonNull: an earlier access to the same array, or to a
// field of the same object, passed its null check. CheckedDimensions: an
// earlier access to the same rectangular array in the block checked the same
// index against that dimension.
internal sealed record RepeatedArrayAccessPlan(ImmutableHashSet<int> Checked, ImmutableHashSet<int> NonNull)
{
    public ImmutableHashSet<(int Offset, int Dimension)> CheckedDimensions { get; init; } = [];
}

// An access whose array and index an earlier access already checked cannot
// fail its checks again: a failed check leaves its block, for a handler or the
// caller, and the dominance roots each handler's first block, so a block a
// handler reaches is dominated by no access the handler's protected block made. Within a block, an access repeats an earlier one while neither its
// array nor its index slot has been stored. Across blocks, a slot that is never
// stored or exposed keeps the reference an earlier access checked for null, so
// an access in a block dominated by one holding such an access skips its null
// check, and one whose index slot is stable too skips both checks when a
// dominating block accessed the same element. A slot stored once, in an entry
// block nothing returns to and before any read of it, holds one value too, as
// the locals field load reuse fills do. Field accesses take part as accesses
// of their object: an instance method that reads several fields of `this`
// checks it once. So do calls of instance methods: a callvirt checks its object
// as a field access does, and a direct call, which checks nothing, takes an
// object an earlier access checked as proven, which the receiver prover reads. A rectangular array's dimensions share their bounds between
// accesses, so within a block an access skips the check of each dimension
// whose index an earlier access to the same array checked against it, as
// `a[j, k] = a[i, k] + a[j, k]` checks k once and j once. Within a block, an
// element read from a reference array at an index, a row x[i] of a jagged
// array, is accessed as an array or object of its own: `x[i][j] = x[j][i]`
// after `t = x[i][j]` checks neither row nor element again. A row stays the
// same reference while neither slot is stored and nothing may store a reference
// to an array element (FieldLoadEffect.ChangesReferenceElements); its facts
// never leave the block.
internal sealed class RepeatedArrayAccessPlanner(
    IStableSlotFinder stableSlots,
    IFieldLoadEffectsFactory effects,
    IArrayAccessOriginTracker origins,
    IArrayAccessRecorderResolver recorders,
    IDominatedAccessProver dominated,
    IAddressTakenVariableFinder addressTaken) : IRepeatedArrayAccessPlanner
{
    private readonly IStableSlotFinder _stableSlots = stableSlots ?? throw new ArgumentNullException(nameof(stableSlots));
    private readonly IFieldLoadEffectsFactory _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IArrayAccessOriginTracker _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IArrayAccessRecorderResolver _recorders = recorders ?? throw new ArgumentNullException(nameof(recorders));
    private readonly IDominatedAccessProver _dominated = dominated ?? throw new ArgumentNullException(nameof(dominated));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public RepeatedArrayAccessPlan Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var graph = controlFlow.Graph;
        var exposed = _addressTaken.Find(graph.MethodBody.Instructions);
        var facts = new ArrayAccessFacts(exposed, _stableSlots.Find(graph, exposed));
        var effects = _effects.Create(graph.MethodBody);
        var indices = new Dictionary<int, int>(graph.MethodBody.Instructions.Length);
        for (var index = 0; index < graph.MethodBody.Instructions.Length; index++)
        {
            indices[graph.MethodBody.Instructions[index].Offset] = index;
        }
        foreach (var block in graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index)))
        {
            var origins = new List<ArrayAccessOrigin>();
            facts.StartBlock();
            foreach (var instruction in block.Instructions)
            {
                if (!controlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack))
                {
                    origins.Clear();
                    facts.ForgetRows();
                    continue;
                }
                if (origins.Count != stack.Length)
                {
                    origins.Clear();
                    origins.AddRange(Enumerable.Repeat(ArrayAccessOrigin.Unknown, stack.Length));
                }
                _recorders.Resolve(instruction.Operation)?.Record(new(block.Index, instruction, stack, origins), facts);
                var effect = effects.Of(indices[instruction.Offset]);
                if (effect is FieldLoadEffect.SlotStore store) facts.Forget(store.Slot);
                _origins.Track(instruction, origins);
                // Another reference may now be in any array element, the rows on the stack included.
                if (effect.ChangesReferenceElements)
                {
                    facts.ForgetRows();
                    for (var i = 0; i < origins.Count; i++)
                        if (origins[i].Of is not null) origins[i] = ArrayAccessOrigin.Unknown;
                }
            }
        }
        _dominated.Prove(graph, facts);
        return facts.ToPlan();
    }
}
