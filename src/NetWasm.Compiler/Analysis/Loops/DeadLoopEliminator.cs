// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IDeadLoopEliminator
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A loop nothing after it can tell ran goes, as LLVM's loop deletion removes a dead loop (isLoopDead): none of its
// instructions has an effect (the body's InstructionEffectClassifierFactory classifier), and each static field it reads belongs to a type with no
// initializer or one an access before the loop initialized (in a block that dominates its header, such as the check
// at the method's entry); it finishes, and so does each loop inside it (LoopFinishReader); every way out goes to one
// block, with nothing on the stack there or at its header; and no local or argument it stores is read after it before
// being stored again, nor has its address taken anywhere in the method, as a read through the address is not a read of
// the slot.
// Its header then jumps to that block, and the rest of the loop goes with it. A loop that might run forever is an
// effect, so a loop not proven to finish stays, whatever its body; one that ends only once its counter wraps around,
// after 2^32 or 2^64 iterations, is finite and goes, as it does in LLVM. Outer loops go first, taking the loops inside
// them along. A method with protected regions is left alone, as local liveness does not follow exceptions, and so is
// one whose control flow is irreducible, where a block can repeat within an iteration without a loop of its own.
//
// Cost: the loops come from one depth-first search and a union-find over the blocks (the loop nesting forest of a
// reducible graph), each block's instructions are classified once, for its innermost loop, and each enclosing loop
// walks its blocks to find its exits, its stores and its counter. Those walks stop at the loop finish reader's budget
// of 32 innermost loops around a block: a loop with more than 32 levels of loops inside it stays. Liveness is
// computed only for the locals and arguments the loops that could go store.
internal sealed class DeadLoopEliminator(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IControlFlowDominanceAnalyzer dominance,
    ILoopNestForestBuilder forests,
    IInstructionEffectClassifierFactory effects,
    ILoopEffectSummarizer loopEffects,
    ILoopFinishReader loopFinishes,
    IInitializedLoopFinder initializedLoops,
    IUniqueExitBlockFinder exits,
    ILoopWriteSummarizer writes,
    ISlotAccessReader slots,
    ILoopMethodBuilder methods,
    ICilSlotLivenessAnalyzer liveness,
    bool enabled) : IDeadLoopEliminator
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly ILoopNestForestBuilder _forests = forests ?? throw new ArgumentNullException(nameof(forests));
    private readonly IInstructionEffectClassifierFactory _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly ILoopEffectSummarizer _loopEffects = loopEffects ?? throw new ArgumentNullException(nameof(loopEffects));
    private readonly ILoopFinishReader _loopFinishes = loopFinishes ?? throw new ArgumentNullException(nameof(loopFinishes));
    private readonly IInitializedLoopFinder _initializedLoops =
        initializedLoops ?? throw new ArgumentNullException(nameof(initializedLoops));
    private readonly IUniqueExitBlockFinder _exits = exits ?? throw new ArgumentNullException(nameof(exits));
    private readonly ILoopWriteSummarizer _writes = writes ?? throw new ArgumentNullException(nameof(writes));
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly ILoopMethodBuilder _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ICilSlotLivenessAnalyzer _liveness = liveness ?? throw new ArgumentNullException(nameof(liveness));

    // What the pass knows of a loop within the budget: none of its instructions, or of its inner loops', has an effect,
    // and every type whose static fields they read is initialized before its header (Quiet); it and its inner loops
    // finish; and the types with an initializer whose static fields it and its inner loops read.
    private sealed class LoopFacts(NaturalLoop loop, bool quiet, bool finishes, HashSet<(EntityKey Type, CliTypeIdentity? Instantiation)> owners)
    {
        public NaturalLoop Loop { get; } = loop;
        public bool Quiet { get; set; } = quiet;
        public bool Finishes { get; } = finishes;
        public HashSet<(EntityKey Type, CliTypeIdentity? Instantiation)> Owners { get; } = owners;
    }

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !body.ExceptionRegions.IsEmpty || !body.Instructions.Any(IsBackwardBranch)) return body;
        var graph = _graphs.Build(body);
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        if (_forests.Build(graph, dominators) is not { Nests.Length: > 0 } forest) return body;
        var instructions = body.Instructions;
        var validated = _stacks.Validate(graph);
        var entryStacks = validated.InstructionEntryStacks;
        var method = _methods.Build(graph, dominators, entryStacks);
        var finishes = _loopFinishes.Read(method, validated, forest);
        // Built for the first loop whose effects are read, as its null check proof walks the whole body.
        IInstructionEffectClassifier? effects = null;
        // Inner loops first, so a loop's inner loops are known when it is.
        var facts = new Dictionary<int, LoopFacts>();
        foreach (var nest in forest.Nests)
        {
            if (!finishes.TryGetValue(nest.Header, out var finish)) continue;
            var children = nest.Children.Select(child => facts[child.Header]).ToList();
            var quiet = children.All(static child => child.Quiet);
            HashSet<(EntityKey Type, CliTypeIdentity? Instantiation)> owners = [.. children.SelectMany(static child => child.Owners)];
            if (quiet)
            {
                effects ??= _effects.For(validated);
                var own = _loopEffects.Summarize(method, effects, entryStacks, nest.Own);
                quiet = own.Quiet;
                owners.UnionWith(own.Owners);
            }
            facts[nest.Header] = new LoopFacts(finish.Loop, quiet, finish.Finishes, owners);
        }
        // A loop stays quiet only when each type it needs is initialized before its header.
        var needs = facts.Values.Where(static fact => fact.Quiet && fact.Owners.Count > 0)
            .ToDictionary(static fact => fact.Loop.Header, static fact => (IReadOnlySet<(EntityKey Type, CliTypeIdentity? Instantiation)>)fact.Owners);
        var initialized = _initializedLoops.Find(method, needs);
        foreach (var header in needs.Keys) facts[header].Quiet = initialized.Contains(header);
        var addressed = new HashSet<Slot>();
        foreach (var instruction in instructions)
        {
            if (_slots.Read(instruction) is { Kind: SlotAccessKind.Address, Slot: var slot }) addressed.Add(slot);
        }
        // The loops that could go, outer ones first, with the locals and arguments they store.
        var candidates = new List<(NaturalLoop Loop, int Exit, HashSet<Slot> Stored)>();
        for (var at = forest.Nests.Length - 1; at >= 0; at--)
        {
            if (!facts.TryGetValue(forest.Nests[at].Header, out var fact) || !fact.Quiet || !fact.Finishes ||
                _exits.Find(method, entryStacks, fact.Loop) is not { } exit)
            {
                continue;
            }
            HashSet<Slot> stored = [.. _writes.Summarize(method, fact.Loop).Stores.Keys];
            if (!stored.Overlaps(addressed)) candidates.Add((fact.Loop, exit, stored));
        }
        if (candidates.Count == 0) return body;
        // Liveness only of the slots those loops store: each is followed back from its reads over the blocks it is live
        // in, and a method's other locals and arguments can be live across all of its loops.
        var liveness = _liveness.Analyze(instructions,
            Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset),
            candidates.SelectMany(static candidate => candidate.Stored).Distinct());
        List<CilInstruction>[]? replacements = null;
        var gone = new HashSet<int>();
        foreach (var (loop, exit, stored) in candidates)
        {
            if (gone.Contains(loop.Header) || stored.Any(slot => liveness.IsLive(slot, method.BlockStarts[exit]))) continue;
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            foreach (var block in loop.Blocks)
            {
                gone.Add(block);
                foreach (var index in method.Indices(block)) replacements[index] = [];
            }
            replacements[method.BlockStarts[loop.Header]] =
                [new CilInstruction(-1, -1, CilOperation.Branch, new CilOperand.BranchTarget(graph.Blocks[exit].StartOffset))];
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }

    // Every cycle in an instruction sequence has a branch to the same or an earlier instruction.
    private static bool IsBackwardBranch(CilInstruction instruction) =>
        instruction.Operand is CilOperand.BranchTarget { Offset: var target } && target <= instruction.Offset;
}
