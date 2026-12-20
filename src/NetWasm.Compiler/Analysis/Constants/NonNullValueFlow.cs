// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The values on a body's stack and in its locals flow through its blocks: a new object or array and a literal are
// references that are not null, a call's result one if the methods it can come from (NonNullCalls.Sources) return no
// null, a field's one if the field never holds null (its need is the field, NonNullFlow.FieldNeed; the references the
// body stores into fields are recorded with their offsets and needs, NonNullFlow.FieldStores), and a value `dup; brtrue` or `ldloc; brtrue` tests is one on the taken edge (brfalse's other edge), in the
// locals that hold it too. A block's entry meets its edges: a value is a reference only if it is one on every edge,
// needing what each edge needs. Only reference locals are followed from block to block, and of those only the ones some
// block reads before it writes them (BlockLocalValues), in a state blocks share where they do not store
// (LocalValueTrie), so a body's cost grows with its instructions, not its locals times its blocks. A local whose address
// is taken is not followed, nor one a finally or fault handler stores: a leave's edge goes straight to its target, past
// the finally that runs on the way. A block no edge followed here enters (a handler, which starts with what was thrown,
// or a block only an endfinally leads to) starts with nothing known.
internal sealed class NonNullValueFlow(ICalledMethodResolver calls, IStackEffectResolver effects) : INonNullValueFlow
{
    // A value that needs more methods than this is taken as possibly null: tracking them is not worth it, and it bounds
    // how often a value's needs can grow, so how often a block is read again.
    internal const int MaximumSources = 64;

    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));

    // What a direct call's result needs, its callee alone, made once a callee: most calls are direct, and bodies are
    // solved on all cores.
    private readonly ConcurrentDictionary<string, ImmutableHashSet<string>> _callees = new(StringComparer.Ordinal);

    // What a field's value needs, the field alone, made once a field.
    private readonly ConcurrentDictionary<EntityKey, ImmutableHashSet<string>> _fields = new();

    // A value: the methods it needs to be a reference that is not null, or null where it may be null; Identity follows
    // the copies dup, stloc and ldloc make within a block.
    private readonly record struct Value(ImmutableHashSet<string>? Needs, int Identity);

    public NonNullFlow Solve(ManagedMethodBody method, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(sites);
        var graph = method.ControlFlow.Graph;
        // Every instruction of a block read here is one the stack validation reached.
        var stacks = method.ControlFlow.InstructionEntryStacks;
        var kinds = graph.MethodBody.Locals;
        var unfollowed = Unfollowed(graph.MethodBody);
        var nonNullArguments = NonNullArguments(graph.MethodBody);
        var values = new BlockLocalValues<ImmutableHashSet<string>?>(graph.Blocks, kinds.Length,
            local => kinds[local] == CliValueKind.ManagedReference && !unfollowed.Contains(local));
        var entries = new NonNullBlockEntry?[graph.Blocks.Length];
        var returned = new bool[graph.Blocks.Length];
        var returns = new ImmutableHashSet<string>?[graph.Blocks.Length];
        // A block read again records its stores again, with what it knows then.
        var fieldStores = new List<NonNullFieldStore>?[graph.Blocks.Length];
        var queued = new bool[graph.Blocks.Length];
        var work = new Queue<int>();
        var identities = 0;
        var nothing = LocalValueTrie<ImmutableHashSet<string>?>.Empty(values.Crossing);
        var stack = new List<Value>();
        // The locals the block read reads or writes, with the values they hold as it goes.
        var touched = new Dictionary<int, Value>();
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
                Enter(unentered, new(new ImmutableHashSet<string>?[Height(graph.Blocks[unentered])], nothing));
                continue;
            }
            queued[block] = false;
            var instructions = graph.Blocks[block].Instructions;
            var entered = entries[block]!;
            stack.Clear();
            foreach (var needs in entered.Stack) stack.Add(new(needs, identities++));
            touched.Clear();
            fieldStores[block]?.Clear();
            Value? tested = null;
            var successors = graph.Successors[block];
            for (var position = 0; position < instructions.Length; position++)
            {
                var instruction = instructions[position];
                var entry = stacks[instruction.Offset];
                if (stack.Count != entry.Length)
                {
                    throw new InvalidOperationException(
                        $"{method.Method.CanonicalName} holds {stack.Count} values at {instruction.Offset}, not the {entry.Length} validated.");
                }
                var target = instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject
                    ? _calls.Resolve(instruction)
                    : null;
                switch (instruction.Operation)
                {
                    case CilOperation.Nop:
                    case CilOperation.CastClass:
                    case CilOperation.Branch:
                        break;
                    case CilOperation.LoadNull:
                        stack.Add(new(null, identities++));
                        break;
                    case CilOperation.LoadArgument when nonNullArguments.Contains(((CilOperand.Index)instruction.Operand).Value):
                        stack.Add(new([], identities++));
                        break;
                    case CilOperation.LoadString:
                        stack.Add(new([], identities++));
                        break;
                    case CilOperation.NewArray:
                        stack[^1] = new([], identities++);
                        break;
                    case CilOperation.NewObject when target is not null:
                        stack.RemoveRange(stack.Count - target.Signature.ParameterTypes.Length, target.Signature.ParameterTypes.Length);
                        stack.Add(new(target.DeclaringType.IsValueType ? null : [], identities++));
                        break;
                    case CilOperation.Call or CilOperation.CallVirtual when target is not null:
                        var arguments = target.Signature.ParameterTypes.Length + (target.Definition.IsStatic ? 0 : 1);
                        stack.RemoveRange(stack.Count - arguments, arguments);
                        if (target.Signature.ReturnType == CliValueKind.Void) break;
                        stack.Add(new(Needs(method.Method, instructions, position, target, sites), identities++));
                        break;
                    case CilOperation.LoadField or CilOperation.LoadStaticField when PushesReference(instructions, position):
                        if (instruction.Operation == CilOperation.LoadField) stack.RemoveAt(stack.Count - 1);
                        stack.Add(new(FieldNeeds(CilOperands.FieldKey(instruction.Operand)), identities++));
                        break;
                    case CilOperation.StoreField or CilOperation.StoreStaticField when entry[^1] == CliValueKind.ManagedReference:
                        (fieldStores[block] ??= []).Add(new(CilOperands.FieldKey(instruction.Operand), instruction.Offset, stack[^1].Needs));
                        stack.RemoveRange(stack.Count - (instruction.Operation == CilOperation.StoreField ? 2 : 1),
                            instruction.Operation == CilOperation.StoreField ? 2 : 1);
                        break;
                    case CilOperation.Duplicate:
                        stack.Add(stack[^1]);
                        break;
                    case CilOperation.Pop:
                        stack.RemoveAt(stack.Count - 1);
                        break;
                    case CilOperation.StoreLocal:
                        var stored = ((CilOperand.Index)instruction.Operand).Value;
                        if (!unfollowed.Contains(stored)) touched[stored] = stack[^1];
                        stack.RemoveAt(stack.Count - 1);
                        break;
                    case CilOperation.LoadLocal:
                        var local = ((CilOperand.Index)instruction.Operand).Value;
                        if (unfollowed.Contains(local))
                        {
                            stack.Add(new(null, identities++));
                            break;
                        }
                        // A local loaded keeps the value it gave, so a test of it says what the local holds.
                        if (!touched.TryGetValue(local, out var loaded))
                        {
                            touched[local] = loaded = new(values.Read(entered.Locals, local), identities++);
                        }
                        stack.Add(loaded);
                        break;
                    case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse:
                        // Only a reference's test says it is not null.
                        tested = entry[^1] == CliValueKind.ManagedReference ? stack[^1] : null;
                        stack.RemoveAt(stack.Count - 1);
                        break;
                    case CilOperation.Return:
                        returned[block] = true;
                        returns[block] = stack.Count != 0 ? stack[^1].Needs : null;
                        break;
                    default:
                        // Any other instruction's values are not known. Where its stack effect is not known, it pops
                        // from the top and pushes at most one value, so the values below the next height less one
                        // keep what is known of them.
                        var height = position + 1 < instructions.Length
                            ? stacks[instructions[position + 1].Offset].Length
                            : successors.IsEmpty ? 0 : Height(graph.Blocks[successors[0]]);
                        var kept = Math.Min(height, _effects.Resolve(instruction) is { } effect
                            ? stack.Count - effect.Pops
                            : Math.Max(0, Math.Min(stack.Count, height - 1)));
                        stack.RemoveRange(kept, stack.Count - kept);
                        while (stack.Count < height) stack.Add(new(null, identities++));
                        break;
                }
            }
            if (!successors.IsEmpty)
            {
                var (taken, notTaken) = tested is null ? (-1, -1) : graph.GetConditionalTargets(block);
                var nonNull = taken == notTaken ? -1 : instructions[^1].Operation == CilOperation.BranchIfTrue ? taken : notTaken;
                var exit = Exit(-1, entered.Locals);
                foreach (var successor in successors)
                {
                    Enter(successor, successor == nonNull ? Exit(tested!.Value.Identity, entered.Locals) : exit);
                }
            }
            values.EndBlock();
        }
        var needed = method.Method.Signature.ReturnType == CliValueKind.ManagedReference
            ? ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal)
            : null;
        for (var block = 0; needed is not null && block < returned.Length; block++)
        {
            if (!returned[block]) continue;
            if (returns[block] is { } needs) needed.UnionWith(needs);
            else needed = null;
        }
        return new(entries, values, needed?.ToImmutable())
        {
            FieldStores = [.. fieldStores.Where(static stores => stores is not null).SelectMany(static stores => stores!)],
        };

        int Height(BasicBlock block) => stacks[block.Instructions[0].Offset].Length;

        // Whether the instruction at the position pushes a reference, as the next instruction's entry stack says; a
        // load that ends its block is left to the instructions whose values are not known.
        bool PushesReference(ImmutableArray<CilInstruction> instructions, int position) => position + 1 < instructions.Length &&
            stacks[instructions[position + 1].Offset][^1] == CliValueKind.ManagedReference;

        // What the block leaves its successors: the value with the identity tested, on the edge where it is not null, is
        // a reference there, in the stack and in the locals that hold it.
        NonNullBlockEntry Exit(int identity, LocalValueTrie<ImmutableHashSet<string>?> state)
        {
            var locals = state;
            foreach (var (local, value) in touched)
            {
                locals = values.Write(locals, local, value.Identity == identity ? [] : value.Needs);
            }
            var exit = new ImmutableHashSet<string>?[stack.Count];
            for (var index = 0; index < exit.Length; index++)
            {
                exit[index] = stack[index].Identity == identity ? [] : stack[index].Needs;
            }
            return new(exit, locals);
        }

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

    // What a call's result needs: the methods it can come from (NonNullCalls.Sources), or null where it is no reference,
    // they are not known, or they are more than are followed.
    private ImmutableHashSet<string>? Needs(MethodInstanceModel caller, ImmutableArray<CilInstruction> block, int position,
        MethodInstanceModel target, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
    {
        if (target.Signature.ReturnType != CliValueKind.ManagedReference) return null;
        if (NonNullCalls.Direct(block, position, target))
        {
            return _callees.GetOrAdd(target.CanonicalName, static name => ImmutableHashSet.Create(StringComparer.Ordinal, name));
        }
        return NonNullCalls.Sources(caller, block, position, target, sites) is { Length: <= MaximumSources } known
            ? ImmutableHashSet.CreateRange(StringComparer.Ordinal, known)
            : null;
    }

    // A value is a reference on both edges only if it is one on each, needing what each needs; a value met with itself,
    // or with one needing no more, stays the same.
    private ImmutableHashSet<string> FieldNeeds(EntityKey field) =>
        _fields.GetOrAdd(field, static key => ImmutableHashSet.Create(StringComparer.Ordinal, NonNullFlow.FieldNeed(key)));

    private static ImmutableHashSet<string>? Meet(ImmutableHashSet<string>? before, ImmutableHashSet<string>? after) =>
        ReferenceEquals(before, after) ? before
        : before is null || after is null ? null
        : after.IsSubsetOf(before) ? before
        : before.Union(after) is { Count: <= MaximumSources } met ? met : null;

    // The arguments no caller passes null (CilMethodBody.NonNullArguments) that the method never stores or takes the
    // address of, which hold what every caller passed everywhere in it.
    private static HashSet<int> NonNullArguments(CilMethodBody body)
    {
        var arguments = body.NonNullArguments.ToHashSet();
        if (arguments.Count == 0) return arguments;
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operation is CilOperation.StoreArgument or CilOperation.LoadArgumentAddress)
            {
                arguments.Remove(((CilOperand.Index)instruction.Operand).Value);
            }
        }
        return arguments;
    }

    // The locals not followed: those whose address the body takes, and those a finally or fault handler stores. The
    // handlers are swept in offset order beside the instructions.
    private static HashSet<int> Unfollowed(CilMethodBody body)
    {
        var unfollowed = new HashSet<int>();
        var handlers = body.ExceptionRegions.Where(static region => region.Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault)
            .ToArray();
        if (handlers.Length == 0)
        {
            foreach (var instruction in body.Instructions)
            {
                if (instruction is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index local }) unfollowed.Add(local.Value);
            }
            return unfollowed;
        }
        var starts = handlers.Select(static region => region.HandlerOffset).Order().ToArray();
        var ends = handlers.Select(static region => region.HandlerOffset + region.HandlerLength).Order().ToArray();
        var (started, ended) = (0, 0);
        foreach (var instruction in body.Instructions.OrderBy(static instruction => instruction.Offset))
        {
            while (started < starts.Length && starts[started] <= instruction.Offset) started++;
            while (ended < ends.Length && ends[ended] <= instruction.Offset) ended++;
            if (instruction is { Operation: CilOperation.LoadLocalAddress or CilOperation.StoreLocal, Operand: CilOperand.Index local } &&
                (instruction.Operation == CilOperation.LoadLocalAddress || started > ended))
            {
                unfollowed.Add(local.Value);
            }
        }
        return unfollowed;
    }
}
