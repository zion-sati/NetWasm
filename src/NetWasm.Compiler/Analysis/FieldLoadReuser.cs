// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

internal interface IFieldLoadReuser
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A field read again while it still holds the value an earlier read found
// takes that value from a local instead: `this._m[this._j] = k` after
// `this._m[this._i] - this._m[this._j]` reads _m and _j once. The read is a
// local or argument's field (`ldloc s; ldfld f`) or a static field, of a value
// that is no struct. It is available where every path to it reads it after
// the last thing that could change it: a store to the field of any object, a
// store to the slot, a call other than a pure Math one, a store through an
// address, or, for statics, a first access to another type's statics, whose
// initializer may run. Slots whose address the method takes and fields whose
// address it takes are left alone. A handler or filter begins knowing nothing
// available, as does the target of a leave out of a finally, whose stores and
// calls the graph's edge skips (ExceptionalFlowFinder), and a filter's reads,
// which run in a funclet with locals of its own, are neither reused nor kept.
// A store makes the value it stores available as a read does, when its object
// is a slot's (`this.length = at + 1; ... this.length`) or the field is
// static, and the field holds the stored value unchanged: a 4- or 8-byte
// integer, a native integer or pointer, or a reference. Every read or store of
// a field that a later read reuses keeps its value in the field's local, and
// the reuse loads the local.
internal sealed class FieldLoadReuser(
    IControlFlowGraphBuilder graphs,
    ICalledMethodResolver calledMethods,
    IFieldRepository fields,
    IFieldStoreOwnerFinder storeOwners,
    IExceptionalFlowFinder exceptionalFlow,
    bool enabled) : IFieldLoadReuser
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IFieldStoreOwnerFinder _storeOwners = storeOwners ?? throw new ArgumentNullException(nameof(storeOwners));
    private readonly IExceptionalFlowFinder _exceptionalFlow =
        exceptionalFlow ?? throw new ArgumentNullException(nameof(exceptionalFlow));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        var instructions = body.Instructions;
        var exposed = instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress)
            .Select(static instruction => new Slot(instruction.Operation == CilOperation.LoadArgumentAddress,
                ((CilOperand.Index)instruction.Operand).Value))
            .ToHashSet();
        var addressed = instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadFieldAddress or CilOperation.LoadStaticFieldAddress)
            .Select(instruction => CilOperands.FieldKey(instruction.Operand))
            .ToHashSet();

        var graph = _graphs.Build(body);
        var flow = _exceptionalFlow.Find(graph);
        var starts = graph.Blocks.Select(static block => block.StartOffset).ToHashSet();
        // A filter's instructions, which take no part.
        var inFilter = flow.FilterBlocks.SelectMany(block => graph.GetBlock(block).Instructions)
            .Select(static instruction => instruction.Offset).ToHashSet();
        // The reads that can take part: the instruction index of the ldfld or ldsfld, with its key and type.
        var reads = new Dictionary<int, (FieldLoadKey Key, CliTypeIdentity Type)>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (!inFilter.Contains(instructions[index].Offset) &&
                Read(instructions, index, starts) is { } read && !addressed.Contains(read.Key.Definition) &&
                !(read.Key.Owner is { } owner && exposed.Contains(owner)) &&
                read.Type.StackKind is not (CliValueKind.ValueType or CliValueKind.Unknown))
            {
                reads[index] = read;
            }
        }
        var stores = Stores(instructions, starts, exposed, addressed);
        foreach (var index in stores.Keys.Where(index => inFilter.Contains(instructions[index].Offset)).ToArray()) stores.Remove(index);
        // Nothing to reuse unless some read's field is read or stored once more.
        var accesses = new Dictionary<FieldLoadKey, int>();
        foreach (var key in reads.Values.Select(static read => read.Key).Concat(stores.Values))
        {
            accesses[key] = accesses.GetValueOrDefault(key) + 1;
        }
        var readKeys = reads.Values.Select(static read => read.Key).ToHashSet();
        if (!accesses.Any(access => access.Value > 1 && readKeys.Contains(access.Key)))
        {
            return body;
        }

        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        var keys = new FieldLoadKeys(accesses.Keys);
        // The key each read or store makes available, by instruction index.
        var made = reads.ToDictionary(static pair => pair.Key, pair => keys.NumberOf(pair.Value.Key));
        foreach (var (index, key) in stores) made.Add(index, keys.NumberOf(key));
        var nothing = FieldLoadAvailability.None(keys);
        var entries = Available(graph, flow, nothing, (block, entry) =>
            Exit(block, entry, nothing, graph, indices, instructions, made));

        var reused = new HashSet<int>();
        foreach (var block in graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index)))
        {
            var available = entries[block.Index]!;
            foreach (var instruction in block.Instructions)
            {
                var index = indices[instruction.Offset];
                if (reads.ContainsKey(index) && available.Holds(made[index])) reused.Add(index);
                available = Transfer(available, nothing, index, instructions, made);
            }
        }
        if (reused.Count == 0) return body;

        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        var cached = new Dictionary<FieldLoadKey, int>();
        // The type of each key's first read.
        var types = new Dictionary<FieldLoadKey, CliTypeIdentity>();
        foreach (var read in reads.Values) types.TryAdd(read.Key, read.Type);
        foreach (var key in reused.Select(index => reads[index].Key).Distinct())
        {
            var type = types[key];
            locals.Add(type.StackKind);
            localTypes.Add(type);
            cached[key] = locals.Count - 1;
        }
        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        foreach (var (index, (key, _)) in reads)
        {
            if (!cached.TryGetValue(key, out var local)) continue;
            var load = new CilInstruction(0, 1, CilOperation.LoadLocal, new CilOperand.Index(local));
            if (reused.Contains(index))
            {
                // The slot load goes with the field read; its offset keeps the local load.
                if (key.Owner is not null)
                {
                    replacements[index - 1] = [load];
                    replacements[index] = [];
                }
                else
                {
                    replacements[index] = [load];
                }
                continue;
            }
            replacements[index] = [instructions[index], new(0, 1, CilOperation.StoreLocal, new CilOperand.Index(local)), load];
        }
        var copied = false;
        foreach (var (index, key) in stores)
        {
            // The stored value stays on the stack for the store, and a copy goes to the local.
            if (!cached.TryGetValue(key, out var local)) continue;
            replacements[index] = [new(0, 1, CilOperation.Duplicate, new CilOperand.None()),
                new(0, 1, CilOperation.StoreLocal, new CilOperand.Index(local)), instructions[index]];
            copied = true;
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = locals.ToImmutable(),
            LocalSignatureTypes = localTypes.ToImmutable(),
            // The copy sits on the stack above everything the store takes.
            MaxStack = copied ? checked(body.MaxStack + 1) : body.MaxStack,
        };
    }

    // The loads available at each reachable block's entry: nothing at the method's entry, at each handler's and
    // filter's, and over a leave out of a finally; elsewhere what every predecessor's exit holds. A block's entry is
    // first what the first predecessor to reach it leaves and only shrinks after, as every exit does, so a block runs
    // again only when its entry changed, earliest in reverse postorder first, and no state is ever all the keys.
    private static FieldLoadAvailability?[] Available(ControlFlowGraph graph, ExceptionalFlow flow,
        FieldLoadAvailability nothing, Func<int, FieldLoadAvailability, FieldLoadAvailability> exit)
    {
        var roots = new List<int> { graph.Entry.Index };
        roots.AddRange(flow.Entries.Where(graph.ReachableBlocks.Contains).Order());
        var places = ReversePostorder(graph, roots);
        var entries = new FieldLoadAvailability?[graph.Blocks.Length];
        var queued = new bool[graph.Blocks.Length];
        var work = new PriorityQueue<int, int>();
        foreach (var root in roots)
        {
            entries[root] = nothing;
            queued[root] = true;
            work.Enqueue(root, places[root]);
        }
        while (work.TryDequeue(out var block, out _))
        {
            queued[block] = false;
            var left = exit(block, entries[block]!);
            foreach (var successor in graph.Successors[block])
            {
                var arriving = flow.FinallyLeaves.Contains((block, successor)) ? nothing : left;
                var entry = entries[successor];
                var met = entry?.Meet(arriving) ?? arriving;
                if (ReferenceEquals(met, entry)) continue;
                entries[successor] = met;
                if (queued[successor]) continue;
                queued[successor] = true;
                work.Enqueue(successor, places[successor]);
            }
        }
        return entries;
    }

    // Each block's place in the reverse postorder of a walk over normal edges from the roots, which reaches every
    // reachable block.
    private static int[] ReversePostorder(ControlFlowGraph graph, List<int> roots)
    {
        var visited = new bool[graph.Blocks.Length];
        var postorder = new List<int>();
        var pending = new Stack<(int Block, int Next)>();
        foreach (var root in roots)
        {
            pending.Push((root, -1));
            while (pending.TryPop(out var top))
            {
                var (block, next) = top;
                if (next < 0)
                {
                    if (visited[block]) continue;
                    visited[block] = true;
                    next = 0;
                }
                var successors = graph.Successors[block];
                if (next < successors.Length)
                {
                    pending.Push((block, next + 1));
                    pending.Push((successors[next], -1));
                    continue;
                }
                postorder.Add(block);
            }
        }
        var places = new int[graph.Blocks.Length];
        for (var index = 0; index < postorder.Count; index++) places[postorder[index]] = postorder.Count - 1 - index;
        return places;
    }

    // What a block leaves available, from what it enters with.
    private FieldLoadAvailability Exit(int block, FieldLoadAvailability entry, FieldLoadAvailability nothing,
        ControlFlowGraph graph, Dictionary<int, int> indices, ImmutableArray<CilInstruction> instructions,
        Dictionary<int, int> made)
    {
        var available = entry;
        foreach (var instruction in graph.GetBlock(block).Instructions)
        {
            available = Transfer(available, nothing, indices[instruction.Offset], instructions, made);
        }
        return available;
    }

    // A slot's field read, `ldloc s; ldfld f` within one block, or a static field read.
    private (FieldLoadKey Key, CliTypeIdentity Type)? Read(ImmutableArray<CilInstruction> instructions, int index, HashSet<int> starts)
    {
        var instruction = instructions[index];
        if (instruction.Operation is not (CilOperation.LoadField or CilOperation.LoadStaticField) ||
            FieldOperand.Describe(instruction.Operand, _fields) is not { } field)
        {
            return null;
        }
        if (instruction.Operation == CilOperation.LoadStaticField)
        {
            return index > 0 && instructions[index - 1].Operation == CilOperation.Volatile
                ? null
                : (new FieldLoadKey(null, field.Field, field.Definition, field.DeclaringType), field.Type);
        }
        if (index == 0 || starts.Contains(instruction.Offset)) return null;
        return Owner(instructions[index - 1]) is { } owner
            ? (new FieldLoadKey(owner, field.Field, field.Definition, field.DeclaringType), field.Type)
            : null;
    }

    // The stores whose value a later read can take: a slot's field store or a static field store, without a prefix,
    // of a field that holds the stored value unchanged.
    private Dictionary<int, FieldLoadKey> Stores(ImmutableArray<CilInstruction> instructions, HashSet<int> starts,
        HashSet<Slot> exposed, HashSet<EntityKey> addressed)
    {
        var stores = new Dictionary<int, FieldLoadKey>();
        var owners = _storeOwners.Find(instructions, starts);
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (instruction.Operation is not (CilOperation.StoreField or CilOperation.StoreStaticField) ||
                index > 0 && instructions[index - 1].Operation is CilOperation.Volatile or CilOperation.Unaligned ||
                FieldOperand.Describe(instruction.Operand, _fields) is not { } field ||
                addressed.Contains(field.Definition) || !HoldsStoredValue(field.Type))
            {
                continue;
            }
            if (instruction.Operation == CilOperation.StoreStaticField)
            {
                stores[index] = new FieldLoadKey(null, field.Field, field.Definition, field.DeclaringType);
            }
            else if (owners.TryGetValue(index, out var owner) && !exposed.Contains(owner))
            {
                stores[index] = new FieldLoadKey(owner, field.Field, field.Definition, field.DeclaringType);
            }
        }
        return stores;
    }

    // Whether a field reads back exactly the stack value stored to it: a narrower integer, a float or an enum
    // whose size the type does not say may be converted on the way in.
    private static bool HoldsStoredValue(CliTypeIdentity type) => type.Shape != CliTypeShape.Modified && type.StackKind switch
    {
        CliValueKind.I8 or CliValueKind.NativeInt => true,
        CliValueKind.I4 => type.Shape == CliTypeShape.Primitive && type.CanonicalName is "primitive:i4" or "primitive:u4",
        // A by-reference type sits on the stack as a managed address.
        CliValueKind.ManagedReference => !type.IsValueType,
        _ => false,
    };

    private static Slot? Owner(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } => new Slot(false, local),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => new Slot(true, argument),
        _ => null,
    };

    // What the instruction leaves available: it kills what it may change, then a read or a store adds its own.
    private FieldLoadAvailability Transfer(FieldLoadAvailability available, FieldLoadAvailability nothing, int index,
        ImmutableArray<CilInstruction> instructions, Dictionary<int, int> made)
    {
        var instruction = instructions[index];
        switch (instruction.Operation)
        {
            case CilOperation.StoreField:
                available = available.WithoutSlotFieldsOf(CilOperands.FieldKey(instruction.Operand));
                break;
            case CilOperation.StoreLocal or CilOperation.StoreArgument:
                available = available.WithoutFieldsOf(new Slot(instruction.Operation == CilOperation.StoreArgument,
                    ((CilOperand.Index)instruction.Operand).Value));
                break;
            case CilOperation.LoadStaticField or CilOperation.StoreStaticField or CilOperation.LoadStaticFieldAddress:
                // A type's first static access may run its initializer; once one of
                // its statics is known read, it has run.
                if (FieldOperand.Describe(instruction.Operand, _fields) is not { } statics ||
                    !available.HoldsStaticOf(statics.DeclaringType))
                {
                    available = nothing;
                }
                if (instruction.Operation == CilOperation.StoreStaticField)
                {
                    available = available.WithoutStaticsOf(CilOperands.FieldKey(instruction.Operand));
                }
                break;
            case CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject:
                if (!(instruction.Operation == CilOperation.Call && _calledMethods.Resolve(instruction) is { } target &&
                        LoopInvariantCallHoister.IsPure(target)))
                {
                    available = nothing;
                }
                break;
            case CilOperation.CallIndirect or CilOperation.StoreObject or CilOperation.CopyObject or CilOperation.CopyBlock or
                CilOperation.InitializeBlock or CilOperation.InitializeObject or CilOperation.CompareExchange:
                available = nothing;
                break;
        }
        return made.TryGetValue(index, out var key) ? available.With(key) : available;
    }
}
