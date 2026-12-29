// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants.NonNullBlocks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System;

namespace NetWasm.Compiler.Analysis.Constants;

// The values on a body's stack and in its locals and arguments flow through its blocks: a new object or array and a literal are
// references that are not null, a call's result one if the methods it can come from (NonNullCalls.Sources) return no
// null, a field's one if the field never holds null (its need is the field, NonNullFlow.FieldNeed; the references the
// body stores into fields are recorded with their offsets and needs, NonNullFlow.FieldStores), and a value `dup; brtrue`,
// `ldloc; brtrue` or `ldarg; brtrue` tests is one on the taken edge (brfalse's other edge), in the locals and arguments
// that hold it too. A block's entry meets its edges: a value is a reference only if it is one on every edge,
// needing what each edge needs. Only reference locals and arguments are followed from block to block, and of those only the ones some
// block reads before it writes them (BlockLocalValues), in a state blocks share where they do not store
// (LocalValueTrie), so a body's cost grows with its instructions, not its locals times its blocks. One whose address
// is taken is not followed, nor one a finally or fault handler stores: a leave's edge goes straight to its target, past
// the finally that runs on the way. A block no edge followed here enters (a handler, which starts with what was thrown,
// or a block only an endfinally leads to) starts with nothing known.
internal sealed class NonNullValueFlow(INonNullSlotFinder slots, INonNullBlockReader blocks) : INonNullValueFlow
{
    // A value that needs more methods than this is taken as possibly null: tracking them is not worth it, and it bounds
    // how often a value's needs can grow, so how often a block is read again.
    internal const int MaximumSources = 64;

    private readonly INonNullSlotFinder _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly INonNullBlockReader _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));

    public NonNullFlow Solve(ManagedMethodBody method, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(sites);
        var graph = method.ControlFlow.Graph;
        var stacks = method.ControlFlow.InstructionEntryStacks;
        var locals = graph.MethodBody.Locals;
        var parameters = method.Method.Signature.ParameterTypes;
        var firstParameter = locals.Length + method.Method.Definition.FirstParameterArgument;
        var found = _slots.Find(graph.MethodBody);
        var values = new BlockLocalValues<ImmutableHashSet<string>?>(graph.Blocks, firstParameter + parameters.Length,
            variable => IsReference(variable) && !found.Unfollowed.Contains(variable),
            instruction => BlockLocalValues<ImmutableHashSet<string>?>.VariableAccess(instruction, locals.Length));
        var body = new NonNullBody(method, sites, values, found);
        var entries = new NonNullBlockEntry?[graph.Blocks.Length];
        var returns = new bool[graph.Blocks.Length];
        var returned = new ImmutableHashSet<string>?[graph.Blocks.Length];
        // A block read again records its stores again, with what it knows then.
        var fieldStores = new List<NonNullFieldStore>?[graph.Blocks.Length];
        var proven = new bool[graph.Blocks.Length];
        var receivers = new List<int>?[graph.Blocks.Length];
        var queued = new bool[graph.Blocks.Length];
        var work = new Queue<int>();
        var nothing = LocalValueTrie<ImmutableHashSet<string>?>.Empty(values.Crossing);
        Enter(graph.Entry.Index, new([], nothing));
        var unentered = 0;
        while (true)
        {
            if (!work.TryDequeue(out var block))
            {
                while (unentered < graph.Blocks.Length &&
                    (entries[unentered] is not null || !stacks.ContainsKey(graph.Blocks[unentered].Instructions[0].Offset)))
                {
                    unentered++;
                }
                if (unentered == graph.Blocks.Length) break;
                Enter(unentered, new(new ImmutableHashSet<string>?[body.Height(graph.Blocks[unentered])], nothing));
                continue;
            }
            queued[block] = false;
            var outcome = _blocks.Read(body, block, entries[block]!);
            fieldStores[block] = outcome.FieldStores;
            proven[block] = outcome.ProvenTest;
            receivers[block] = outcome.ProvenReceivers;
            if (outcome.Returns) (returns[block], returned[block]) = (true, outcome.Returned);
            foreach (var successor in graph.Successors[block])
            {
                Enter(successor, successor == outcome.TestedSuccessor ? outcome.TestedExit! : outcome.Exit!);
            }
        }
        var needed = method.Method.Signature.ReturnType == CliValueKind.ManagedReference
            ? ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal)
            : null;
        for (var block = 0; needed is not null && block < returns.Length; block++)
        {
            if (!returns[block]) continue;
            if (returned[block] is { } needs) needed.UnionWith(needs);
            else needed = null;
        }
        return new(entries, values, needed?.ToImmutable())
        {
            FieldStores = [.. fieldStores.Where(static stores => stores is not null).SelectMany(static stores => stores!)],
            ProvenTests = [.. graph.Blocks.Where(block => proven[block.Index]).Select(static block => block.Instructions[^1].Offset)],
            ProvenReceivers = [.. receivers.Where(static offsets => offsets is not null).SelectMany(static offsets => offsets!)],
        };

        // The object of an instance method, which comes before its parameters, is not followed.
        bool IsReference(int variable) => variable < locals.Length
            ? locals[variable] == CliValueKind.ManagedReference
            : variable >= firstParameter && parameters[variable - firstParameter] == CliValueKind.ManagedReference;

        // Meets what reaches a block from one more edge with what is known of its entry, and reads it again if that
        // changed.
        void Enter(int block, NonNullBlockEntry arriving)
        {
            var known = entries[block];
            if (known is null)
            {
                // Its own copy of the stack: one exit enters every successor, and meets change entries in place.
                entries[block] = arriving with { Stack = (ImmutableHashSet<string>?[])arriving.Stack.Clone() };
            }
            else
            {
                var changed = false;
                for (var index = 0; index < known.Stack.Length; index++)
                {
                    var met = Meet(known.Stack[index], arriving.Stack[index]);
                    if (ReferenceEquals(met, known.Stack[index])) continue;
                    known.Stack[index] = met;
                    changed = true;
                }
                var locals = known.Locals.Meet(arriving.Locals, Meet);
                if (!ReferenceEquals(locals, known.Locals))
                {
                    entries[block] = known with { Locals = locals };
                    changed = true;
                }
                if (!changed) return;
            }
            if (queued[block]) return;
            queued[block] = true;
            work.Enqueue(block);
        }
    }

    // A value is a reference on both edges only if it is one on each, needing what each needs; a value met with itself,
    // or with one needing no more, stays the same.
    private static ImmutableHashSet<string>? Meet(ImmutableHashSet<string>? before, ImmutableHashSet<string>? after) =>
        ReferenceEquals(before, after) ? before
        : before is null || after is null ? null
        : after.IsSubsetOf(before) ? before
        : before.Union(after) is { Count: <= MaximumSources } met ? met : null;
}
