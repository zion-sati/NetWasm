// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A constant a local holds: an int32 value, a null reference, an array whose length is known (Value), as `new T[0]`
// is: its ldlen is that length, so a loop over it, an inlined enumerator's included, runs its count of times; a
// reference known only not to be null (IsObject): a literal, a new object of a class, an array of a length not known;
// or a floating value of a float32 or float64 local (Float), kept by its bits, so +0.0 and -0.0, and NaNs of different
// payloads, are different constants where paths meet, as they are to code that reads them.
internal readonly record struct KnownConstant(
    bool IsNull, int Value, bool IsArray = false, bool IsObject = false, CliValueKind? Float = null, long Bits = 0)
{
    public static KnownConstant Null => new(true, 0);

    public static KnownConstant NonNull => new(false, 0, IsObject: true);

    public static KnownConstant Int32(int value) => new(false, value);

    public static KnownConstant ArrayOfLength(int length) => new(false, length, IsArray: true);

    // An ldc.r4's or ldc.r8's value, in the kind of local it may be stored to: a float32 one takes only an ldc.r4's.
    public static KnownConstant Floating(double value, CliValueKind kind) =>
        new(false, 0, Float: kind, Bits: BitConverter.DoubleToInt64Bits(value));

    public bool IsInt32 => !IsNull && !IsArray && !IsObject && Float is null;

    // A floating constant's value; a float32's widens exactly.
    public double FloatingValue => BitConverter.Int64BitsToDouble(Bits);

    // A reference that is not null: an array of a known length or any other reference known not to be null.
    public bool IsNonNull => IsArray || IsObject;
}

// The constant each local load or ldlen reads, whichever way control reaches it: a read-only view, by the load's offset.
internal sealed class ConstantValueFacts(IReadOnlyDictionary<int, KnownConstant> loads) : IEntryLookup<int, KnownConstant>
{
    public static ConstantValueFacts None { get; } = new(new Dictionary<int, KnownConstant>());

    // The constant the ldloc or ldlen at this offset reads on every path to it.
    public bool TryGetValue(int offset, out KnownConstant value) => loads.TryGetValue(offset, out value);
}

// Which constants locals hold across a method's blocks: a value pushed in one block and stored to a local in another,
// or a local stored before a call and read after it, as an inlined callee's guard reads its argument after the bounds
// checks of the arguments that follow it.
internal interface IConstantValueFlow
{
    ConstantValueFacts Solve(ControlFlowGraph graph);
}

// Forward over the graph. A block starts with what every normal predecessor agrees on; an exception handler, a filter,
// and a catch handler a filter leads to, start knowing nothing (the graph has no edge from endfilter to its handler), and
// so does any reachable block the graph gives no processed predecessor, so a block the analysis never reached cannot
// leave a join to the paths it did. Only int32 and object-reference locals and arguments whose address is never taken are
// followed (an argument a starg writes, as a specialized copy's constant argument or C#'s reassigned parameter), so no store
// through an address goes unseen, and none that a finally or fault handler stores: the graph takes a leave straight
// to its target, past the finally that runs on the way. An instruction whose stack effect is unknown forgets the
// evaluation stack, not the locals: nothing but a store or an address writes a local. It forgets only the values it
// may take: the stack is then the values pushed after it over a base of unknown depth, as a handler's is, so the
// constants a block pushes after a stackalloc still reach the locals it stores them to, and the blocks it leads to. The
// state from block to block holds only the followed locals some block reads before it writes them; every other
// followed local is written before it is read in each block that reads it, as each condition's local in Debug IL is,
// so its value lives within a block.
// Holding every local at every block would take memory quadratic in a long else-if chain's length in Debug IL. Those
// locals are a LocalValueTrie, which blocks share where they do not store: a loop's counter is a local of its own, so
// an array of them all at every block grew with a method's loops squared.
internal sealed class ConstantValueFlow(IStackEffectResolver effects, IStaticArrayLengthReader staticArrays) : IConstantValueFlow
{
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IStaticArrayLengthReader _staticArrays = staticArrays ?? throw new ArgumentNullException(nameof(staticArrays));

    public ConstantValueFacts Solve(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var body = graph.MethodBody;
        var tracked = TrackedVariables(body);
        if (tracked is null)
        {
            if (!body.Instructions.Any(LoadsKnownArray)) return ConstantValueFacts.None;
            tracked = new bool[body.Locals.Length + Arguments(body.Method)];
        }

        var blocks = graph.Blocks;
        var localCount = body.Locals.Length;
        var locals = new BlockLocalValues<KnownConstant?>(blocks, tracked.Length, variable => tracked[variable],
            instruction => Access(instruction, localCount));
        var handlerStarts = HandlerStarts(body);
        bool IsUnknownEntry(int index) => IsHandlerEntry(graph, index) || handlerStarts.Contains(blocks[index].StartOffset);
        var entries = new State?[blocks.Length];
        entries[graph.Entry.Index] = State.Start(locals.Crossing);
        var pending = new Queue<int>();
        var queued = new bool[blocks.Length];
        void Enqueue(int index)
        {
            if (queued[index]) return;
            pending.Enqueue(index);
            queued[index] = true;
        }
        Enqueue(graph.Entry.Index);
        for (var index = 0; index < blocks.Length; index++)
        {
            if (IsUnknownEntry(index) && index != graph.Entry.Index)
            {
                entries[index] = State.Start(locals.Crossing);
                Enqueue(index);
            }
        }

        // A reachable block is the entry, a handler or filter start, or a successor of a block reached here; a block
        // left without a state yields no facts.
        while (pending.TryDequeue(out var block))
        {
            queued[block] = false;
            var exit = Transfer(blocks[block], entries[block]!.Copy(), body, tracked, locals, loads: null);
            foreach (var successor in graph.Successors[block])
            {
                if (IsUnknownEntry(successor)) continue;
                var merged = entries[successor] is { } known ? State.Meet(known, exit) : exit.Copy();
                if (entries[successor] is { } previous && previous.SameAs(merged)) continue;
                entries[successor] = merged;
                Enqueue(successor);
            }
        }

        var facts = new Dictionary<int, KnownConstant>();
        foreach (var block in blocks)
        {
            if (entries[block.Index] is { } entry) Transfer(block, entry.Copy(), body, tracked, locals, facts);
        }
        return facts.Count == 0 ? ConstantValueFacts.None : new ConstantValueFacts(facts);
    }

    // An array whose length is read where it is loaded is in no local.
    private bool LoadsKnownArray(CilInstruction instruction) =>
        instruction.Operation == CilOperation.LoadStaticField && _staticArrays.Read(CilOperands.FieldKey(instruction.Operand)) is not null;

    // The int32, floating and object-reference locals and arguments no instruction takes the address of and no finally or fault
    // handler stores, or null when there are none or nothing stores to one: a variable is numbered as Access numbers it.
    // An argument is followed only where a starg stores to it, since one nothing stores holds only the value it was
    // passed, which nothing here knows. An instance method's `this` is not followed.
    private static bool[]? TrackedVariables(CilMethodBody body)
    {
        var localCount = body.Locals.Length;
        var tracked = new bool[localCount + Arguments(body.Method)];
        var any = false;
        for (var variable = 0; variable < tracked.Length; variable++)
        {
            tracked[variable] = Kind(body, variable) is CliValueKind.I4 or CliValueKind.ManagedReference or CliValueKind.F4 or
                CliValueKind.F8;
            any |= tracked[variable];
        }

        if (!any) return null;
        var stored = false;
        var storedArguments = new bool[tracked.Length];
        (int Start, int End)[]? cleanup = null;
        foreach (var instruction in body.Instructions)
        {
            if (instruction is not { Operand: CilOperand.Index index }) continue;
            var variable = instruction.Operation switch
            {
                CilOperation.LoadLocalAddress or CilOperation.StoreLocal => index.Value,
                CilOperation.LoadArgumentAddress or CilOperation.StoreArgument => localCount + index.Value,
                _ => -1,
            };
            if ((uint)variable >= (uint)tracked.Length) continue;
            var stores = instruction.Operation is CilOperation.StoreLocal or CilOperation.StoreArgument;
            if (!stores || InAny(cleanup ??= FinallyAndFaultHandlers(body), instruction.Offset)) tracked[variable] = false;
            stored |= stores;
            storedArguments[variable] |= stores;
        }

        for (var argument = localCount; argument < tracked.Length; argument++) tracked[argument] &= storedArguments[argument];
        return stored && Array.IndexOf(tracked, true) >= 0 ? tracked : null;
    }

    // The arguments a method's IL numbers: its parameters, after `this` for an instance method.
    private static int Arguments(MethodDefinitionModel method) => method.ArgumentCount;

    // A variable's kind: a local's, or a parameter's; an instance method's `this` has none.
    private static CliValueKind? Kind(CilMethodBody body, int variable)
    {
        if (variable < body.Locals.Length) return body.Locals[variable];
        var parameter = variable - body.Locals.Length - body.Method.FirstParameterArgument;
        return parameter >= 0 ? body.Method.Signature.ParameterTypes[parameter] : null;
    }

    // A load or store of a local or an argument, as the variable the flow numbers it: the locals, then the arguments.
    private static (int Variable, bool Stores)? Access(CilInstruction instruction, int localCount) => instruction switch
    {
        { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index argument } => (localCount + argument.Value, true),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index argument } => (localCount + argument.Value, false),
        _ => BlockLocalValues<KnownConstant?>.LocalAccess(instruction),
    };

    // The offsets finally and fault handlers cover, as sorted ranges that neither overlap nor touch, so whether a
    // handler holds a store is a binary search: a scan of every region for each store made a method with N protected
    // blocks cost N squared.
    private static (int Start, int End)[] FinallyAndFaultHandlers(CilMethodBody body)
    {
        var ranges = body.ExceptionRegions
            .Where(static region => region.Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault &&
                region.HandlerLength > 0)
            .Select(static region => (Start: region.HandlerOffset, End: region.HandlerOffset + region.HandlerLength))
            .OrderBy(static range => range.Start)
            .ToList();
        var merged = new List<(int Start, int End)>(ranges.Count);
        foreach (var range in ranges)
        {
            if (merged.Count > 0 && range.Start <= merged[^1].End)
                merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, range.End));
            else
                merged.Add(range);
        }
        return [.. merged];
    }

    private static bool InAny((int Start, int End)[] ranges, int offset)
    {
        var low = 0;
        var high = ranges.Length - 1;
        while (low <= high)
        {
            var middle = low + ((high - low) >> 1);
            if (offset < ranges[middle].Start) high = middle - 1;
            else if (offset >= ranges[middle].End) low = middle + 1;
            else return true;
        }
        return false;
    }

    // The first instruction of every handler and filter.
    private static HashSet<int> HandlerStarts(CilMethodBody body)
    {
        var starts = new HashSet<int>();
        foreach (var region in body.ExceptionRegions)
        {
            starts.Add(region.HandlerOffset);
            if (region.FilterOffset is { } filter) starts.Add(filter);
        }
        return starts;
    }

    // The graph's exceptional predecessors hold every block, most with none.
    private static bool IsHandlerEntry(ControlFlowGraph graph, int block) =>
        !graph.ExceptionalPredecessors[block].IsDefaultOrEmpty;

    private State Transfer(BasicBlock block, State state, CilMethodBody body, bool[] tracked,
        BlockLocalValues<KnownConstant?> locals, Dictionary<int, KnownConstant>? loads)
    {
        foreach (var instruction in block.Instructions)
        {
            switch (instruction.Operation)
            {
                case CilOperation.LoadInt32 when instruction.Operand is CilOperand.ConstantI4 constant:
                    state.Push(KnownConstant.Int32(constant.Value));
                    break;
                case CilOperation.LoadFloat64 when instruction.Operand is CilOperand.ConstantF8 float64:
                    state.Push(KnownConstant.Floating(float64.Value, CliValueKind.F8));
                    break;
                case CilOperation.LoadFloat32 when instruction.Operand is CilOperand.ConstantF4 float32:
                    state.Push(KnownConstant.Floating(float32.Value, CliValueKind.F4));
                    break;
                case CilOperation.LoadNull:
                    state.Push(KnownConstant.Null);
                    break;
                case CilOperation.LoadString:
                    state.Push(KnownConstant.NonNull);
                    break;
                case CilOperation.NewArray:
                    state.Push(state.Pop() is { IsInt32: true, Value: >= 0 and var length }
                        ? KnownConstant.ArrayOfLength(length)
                        : KnownConstant.NonNull);
                    break;
                // A new object of a class is a reference that is not null; a value type's is a value.
                case CilOperation.NewObject when instruction.Operand is CilOperand.MethodInstance { Value.DeclaringType: var type } &&
                    _effects.Resolve(instruction) is var (arguments, _):
                    for (var argument = 0; argument < arguments; argument++) state.Pop();
                    state.Push(type.IsValueType ? null : KnownConstant.NonNull);
                    break;
                case CilOperation.LoadArrayLength:
                    KnownConstant? read = state.Pop() is { IsArray: true, Value: var arrayLength } ? KnownConstant.Int32(arrayLength) : null;
                    if (read is { } constantLength && loads is not null) loads[instruction.Offset] = constantLength;
                    state.Push(read);
                    break;
                case CilOperation.LoadStaticField:
                    state.Push(_staticArrays.Read(CilOperands.FieldKey(instruction.Operand)) is { } staticLength
                        ? KnownConstant.ArrayOfLength(staticLength)
                        : null);
                    break;
                case CilOperation.ConvertInt32:
                    state.Push(state.Pop() is { IsInt32: true } converted ? converted : null);
                    break;
                case CilOperation.LoadLocal or CilOperation.LoadArgument when Access(instruction, body.Locals.Length) is { } load &&
                    (uint)load.Variable < (uint)tracked.Length:
                    var value = tracked[load.Variable] ? locals.Read(state.Locals, load.Variable) : null;
                    if (value is { } known && loads is not null) loads[instruction.Offset] = known;
                    state.Push(value);
                    break;
                case CilOperation.StoreLocal or CilOperation.StoreArgument when Access(instruction, body.Locals.Length) is { } store &&
                    (uint)store.Variable < (uint)tracked.Length:
                    var stored = state.Pop();
                    if (tracked[store.Variable]) state.Locals = locals.Write(state.Locals, store.Variable, Accepts(Kind(body, store.Variable), stored));
                    break;
                case CilOperation.Duplicate:
                    var top = state.Pop();
                    state.Push(top);
                    state.Push(top);
                    break;
                case CilOperation.Branch:
                    break;
                case CilOperation.Leave:
                    state.Forget();
                    break;
                case CilOperation.Throw:
                    state.Pop();
                    break;
                case CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or
                    CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfGreaterThanUnsigned or
                    CilOperation.BranchIfGreaterThanOrEqualSigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
                    CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanUnsigned or
                    CilOperation.BranchIfLessThanOrEqualSigned or CilOperation.BranchIfLessThanOrEqualUnsigned:
                    state.Pop();
                    state.Pop();
                    break;
                default:
                    if (_effects.Resolve(instruction) is var (pops, pushes))
                    {
                        for (var pop = 0; pop < pops; pop++) state.Pop();
                        for (var push = 0; push < pushes; push++) state.Push(null);
                    }
                    else
                    {
                        state.Forget();
                    }
                    break;
            }
        }
        locals.EndBlock();
        return state;
    }

    // What a store leaves in a local or argument of this kind: a null or a reference that is not null in a reference one,
    // an int32 in an int32 one, an ldc.r8's value in a float64 one and an ldc.r4's in a float32 one.
    private static KnownConstant? Accepts(CliValueKind? kind, KnownConstant? value) => value switch
    {
        { IsNull: true } or { IsNonNull: true } when kind == CliValueKind.ManagedReference => value,
        { IsInt32: true } when kind == CliValueKind.I4 => value,
        { Float: { } floating } when kind == floating => value,
        _ => null,
    };

    // The evaluation stack: the values pushed since the last instruction whose effect is unknown, or since the block's
    // entry, over values below that are unknown; a pop past the known values reads one of those. Validated IL enters a
    // block at one depth, so where two paths meet their known values line up from the top.
    private sealed class State
    {
        // Two references that are not null meet as one that is not null, whatever else differs.
        private static readonly Func<KnownConstant?, KnownConstant?, KnownConstant?> MeetValue =
            static (left, right) => left == right ? left
                : left is { IsNonNull: true } && right is { IsNonNull: true } ? KnownConstant.NonNull
                : null;

        private readonly List<KnownConstant?> _stack;

        private State(LocalValueTrie<KnownConstant?> locals, List<KnownConstant?> stack)
        {
            Locals = locals;
            _stack = stack;
        }

        // Persistent: a copy shares it, and a store replaces it.
        internal LocalValueTrie<KnownConstant?> Locals { get; set; }

        // The method's entry, and a handler's start, which knows nothing of the locals.
        internal static State Start(int locals) => new(LocalValueTrie<KnownConstant?>.Empty(locals), []);

        internal State Copy() => new(Locals, [.. _stack]);

        internal void Push(KnownConstant? value) => _stack.Add(value);

        internal KnownConstant? Pop()
        {
            if (_stack.Count == 0) return null;
            var value = _stack[^1];
            _stack.RemoveAt(_stack.Count - 1);
            return value;
        }

        internal void Forget() => _stack.Clear();

        internal static State Meet(State left, State right)
        {
            var locals = left.Locals.Meet(right.Locals, MeetValue);
            var count = Math.Min(left._stack.Count, right._stack.Count);
            var stack = new List<KnownConstant?>(count);
            for (var index = 0; index < count; index++)
            {
                stack.Add(MeetValue(left._stack[left._stack.Count - count + index], right._stack[right._stack.Count - count + index]));
            }
            return new State(locals, stack);
        }

        internal bool SameAs(State other)
        {
            if (!Locals.SameAs(other.Locals) || _stack.Count != other._stack.Count) return false;
            for (var index = 0; index < _stack.Count; index++)
            {
                if (_stack[index] != other._stack[index]) return false;
            }
            return true;
        }
    }
}
