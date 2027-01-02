// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

// Runs each block on the stack it starts with, again whenever a join changes that stack.
internal sealed class TypedStackValidator(
    IEntryStackFinder entries,
    IInstructionStackEffectApplier effects,
    IStackMerger merger) : ITypedStackValidator
{
    private readonly IEntryStackFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IInstructionStackEffectApplier _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IStackMerger _merger = merger ?? throw new ArgumentNullException(nameof(merger));

    public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var entryStacks = new Dictionary<int, ImmutableArray<CliValueKind>>();
        var pending = new Queue<int>();
        foreach (var entry in _entries.Find(graph))
        {
            entryStacks.Add(entry.Block, entry.Stack);
            pending.Enqueue(entry.Block);
        }
        var instructionStacks = new InstructionStacks(graph.Blocks);
        var exitStacks = new Dictionary<int, ImmutableArray<CliValueKind>>();
        var coercions = new List<ImplicitCoercion>();
        var maximumDepth = 0;
        while (pending.TryDequeue(out var blockIndex))
        {
            var block = graph.GetBlock(blockIndex);
            var stack = new EvaluationStack(graph.MethodBody, block.Instructions[0], entryStacks[blockIndex], coercions);
            var before = instructionStacks.Of(blockIndex);
            for (var index = 0; index < before.Length; index++)
            {
                stack.Instruction = block.Instructions[index];
                before[index] = stack.Share();
                _effects.Apply(stack);
                maximumDepth = Math.Max(maximumDepth, stack.Count);
                if (stack.Count > graph.MethodBody.MaxStack)
                {
                    throw stack.Invalid("evaluation stack exceeds maxstack");
                }
            }
            var outgoing = stack.Share();
            exitStacks[blockIndex] = outgoing;
            foreach (var successor in graph.Successors[blockIndex])
            {
                if (!entryStacks.TryGetValue(successor, out var existing))
                {
                    entryStacks.Add(successor, outgoing);
                    pending.Enqueue(successor);
                }
                else if (!existing.AsSpan().SequenceEqual(outgoing.AsSpan()))
                {
                    var merged = _merger.Merge(existing, outgoing) ?? throw stack.Invalid(
                        $"incompatible evaluation stack at merge into IL_{graph.GetBlock(successor).StartOffset:x4}");
                    if (!merged.AsSpan().SequenceEqual(existing.AsSpan()))
                    {
                        entryStacks[successor] = merged;
                        pending.Enqueue(successor);
                    }
                }
            }
        }

        return new ValidatedControlFlowGraph(
            graph,
            StackDictionary.From(entryStacks),
            instructionStacks.ToTable())
        {
            MaximumStackDepth = maximumDepth,
            ExitStacks = StackDictionary.From(exitStacks),
            ImplicitCoercions = [.. coercions.Distinct()],
        };
    }
}
