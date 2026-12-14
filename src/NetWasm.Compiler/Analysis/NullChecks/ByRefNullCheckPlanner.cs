// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks;

internal interface IByRefNullCheckPlanner
{
    // The offsets of the instructions that dereference managed addresses none of which can be null.
    ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow);
}

// Reading or writing through a managed address throws NullReferenceException where the address is 0, as on Mono AOT,
// so the emitters check each address an instruction dereferences unless this proves it non-null. The address of a
// local, argument, static, array element or field is never null (ldelema, ldflda and unbox check their own object or
// address), nor is Unsafe's retyping of such an address, nor the data reference of an array; an offset from one can be
// 0, so offsetting proves nothing, except within a static's initial data (a table a port reads by a masked index): an
// address no further into the data than its last byte is no more 0 than the data's own. A local or argument whose
// address an instruction dereferenced holds a non-null one afterwards: in that block until stored, and in the blocks that
// block strictly dominates when every store of it is of a non-null address; so does a slot such a store wrote in a block
// that strictly dominates the access's own. An argument no caller passes null (CilMethodBody.NonNullArguments, which the
// program's constant argument reducer records) holds one where the method starts, as if its first block had dereferenced
// it there when no branch enters that block, and everywhere, handlers included, when the method never stores it. Only
// stores and taken addresses in reachable blocks count: a twinned loop's original, left in the body until the
// unreachable code is erased, never runs. A slot whose address the method takes can change without a store instruction,
// so it is not followed. A handler or filter begins where control arrives from
// wherever its protected block throws, so the dominance that carries a block's proofs to others roots each of their
// first blocks: nothing the protected block proved reaches into a handler, and a block reached from both gets only what
// both paths proved. A handler enters only at a block's start, and a handler's entry has none of the values its
// protected block's blocks left on the stack.
//
// An access that read or wrote an address's bytes without throwing or trapping shows the address was in the linear
// memory, so an address of the same slots at most 64 KiB above it is not 0 (AddressWitnesses): Fill's and IndexOf's
// unrolled Unsafe.Add(ref r, i + k) after the first. Addresses are followed as linear values of unexposed slots
// (LinearValue), through the block and into the blocks only it enters; a store of the slot plus a constant, as a loop's
// counter takes, moves what was reached to the slot's new value.
//
// Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(array), index) is the address of an element where the index is
// below the array's length (IArrayIndexBoundsAnalysis), both read from slots: it then lies within the array's elements,
// which a non-null object holds, so it is neither 0 nor past the top of the address space. Unsafe.Add must step by the
// data reference's own element type, as an array of T holds elements of T's size; the reference is followed only as the
// data reference pushes it, not through a store or Unsafe's retyping.
internal sealed class ByRefNullCheckPlanner(
    IControlFlowDominanceAnalyzer dominance,
    IStackEffectResolver stackEffects,
    ICalledMethodResolver calledMethods,
    IRuntimeIntrinsicRegistry intrinsics,
    IIntegerRangeAnalysis ranges,
    IArrayIndexBoundsAnalysis bounds,
    int nativeIntegerSize) : IByRefNullCheckPlanner
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ??
        throw new ArgumentNullException(nameof(dominance));
    private readonly IStackEffectResolver _stackEffects = stackEffects ??
        throw new ArgumentNullException(nameof(stackEffects));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));
    private readonly IIntegerRangeAnalysis _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));
    private readonly IArrayIndexBoundsAnalysis _bounds = bounds ?? throw new ArgumentNullException(nameof(bounds));
    // On wasm32 an int32 is native width: its arithmetic and its widening are exact modulo 2^32, as addresses are.
    private readonly bool _int32IsNative = nativeIntegerSize switch
    {
        4 => true,
        8 => false,
        _ => throw new ArgumentOutOfRangeException(nameof(nativeIntegerSize), nativeIntegerSize, "A native int has 4 or 8 bytes."),
    };

    public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var graph = controlFlow.Graph;
        var body = graph.MethodBody;
        var planned = graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index)).ToArray();
        var instructions = planned.SelectMany(static block => block.Instructions).ToArray();
        var exposed = instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress)
            .Select(static instruction => new Slot(instruction.Operation == CilOperation.LoadArgumentAddress,
                ((CilOperand.Index)instruction.Operand!).Value))
            .ToHashSet();
        var stores = instructions.Select(Stored).OfType<Slot>().GroupBy(static slot => slot)
            .ToDictionary(static group => group.Key, static group => group.Count());
        var state = new PlanState(exposed, stores, Offsets(controlFlow), Bounds(controlFlow), body.NonNullArguments);
        // What each planned block leaves on the stack, for the blocks it enters.
        var exits = new Dictionary<int, List<Origin>>();
        // The addresses each planned block's accesses had reached by its end, and the values its slots held.
        var reached = new Dictionary<int, (AddressWitnesses Witnesses, StoredValues Values)>();
        foreach (var block in planned)
        {
            var (witnesses, values) = Reached(graph, block, reached);
            var local = new BlockState(witnesses, values);
            if (block.Index == graph.Entry.Index && graph.Predecessors[block.Index].IsEmpty) Seed(local, block.Index, state);
            exits[block.Index] = PlanBlock(controlFlow, block, state, Entry(controlFlow, block, exits), local);
            reached[block.Index] = (local.Witnesses, local.Values);
        }
        if (state.Unproven.Count != 0 && state.ShownNonNull.Count != 0)
        {
            // A slot loaded before the block stored it holds what it held when the block began: non-null when every
            // store of it is non-null and a block that strictly dominates this one dereferenced it or stored it.
            var walk = DominatorTreeWalk.Of(graph, _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks));
            var below = new Dictionary<Slot, StrictlyDominatedBlocks?>();
            foreach (var (block, offset, slots) in state.Unproven)
            {
                if (slots.All(slot => Below(slot, walk, below, state)?.Contains(block) == true)) state.Proven.Add(offset);
            }
        }
        return state.Proven.ToImmutable();
    }

    // The furthest each Unsafe offsetting of an address goes, in bytes, where a range shows it goes no further and not
    // back: only a body that addresses a static's initial data has an address whose room an offset can stay within,
    // so the ranges are found for those bodies alone. An int offset's range is the call's; a native one is read before
    // the conversion in the same block that made it, which must fit an int32, since a wider value would truncate.
    private Dictionary<int, Int128> Offsets(ValidatedControlFlowGraph controlFlow)
    {
        var instructions = controlFlow.Graph.MethodBody.Instructions;
        var offsets = new Dictionary<int, Int128>();
        if (!instructions.Any(static instruction => Room(instruction) is not null)) return offsets;
        var starts = controlFlow.Graph.Blocks.Select(static block => block.StartOffset).ToHashSet();
        var calls = new List<(int Index, int Read, Int128 Size)>();
        for (var index = 1; index < instructions.Length; index++)
        {
            if (instructions[index].Operation != CilOperation.Call || _calledMethods.Resolve(instructions[index]) is not { } callee ||
                !_intrinsics.TryGetIntrinsic(callee.Definition.Key, out var intrinsic) ||
                callee.Signature.ParameterTypes is not [CliValueKind.ManagedAddress, var kind])
            {
                continue;
            }
            int? size = intrinsic switch
            {
                RuntimeIntrinsic.UnsafeAdd when callee.MethodArguments is [var element] => KnownSizeRewriter.Size(element),
                RuntimeIntrinsic.UnsafeAddByteOffset => 1,
                _ => null,
            };
            var read = kind == CliValueKind.I4 ? index
                : instructions[index - 1].Operation is CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt &&
                    !starts.Contains(instructions[index].Offset) ? index - 1
                : -1;
            if (size is { } known && read >= 0) calls.Add((index, read, known));
        }
        if (calls.Count == 0) return offsets;
        var stacks = _ranges.StacksAt(controlFlow, calls.Select(call => instructions[call.Read].Offset).ToHashSet());
        foreach (var (index, read, size) in calls)
        {
            if (stacks.TryGetValue(instructions[read].Offset, out var stack) && stack is [.., { } range] &&
                range.Within(new IntegerRange(0, int.MaxValue)))
            {
                offsets[instructions[index].Offset] = range.High * size;
            }
        }
        return offsets;
    }

    // The bytes a static's initial data holds from its address on, which ldsflda pushes.
    private static int? Room(CilInstruction instruction) => instruction is
    {
        Operation: CilOperation.LoadStaticFieldAddress,
        Operand: CilOperand.FieldInstance { Value.Definition.InitialData: { IsDefaultOrEmpty: false } data },
    } ? data.Length : null;

    // The bounds where each Unsafe.Add starts, found only for a body that also takes an array's data reference.
    private IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Bounds(ValidatedControlFlowGraph controlFlow)
    {
        var adds = new HashSet<int>();
        var data = false;
        foreach (var instruction in controlFlow.Graph.MethodBody.Instructions)
        {
            switch (Intrinsic(instruction))
            {
                case RuntimeIntrinsic.UnsafeAdd:
                    adds.Add(instruction.Offset);
                    break;
                case RuntimeIntrinsic.GetArrayDataReference:
                    data = true;
                    break;
            }
        }
        return data && adds.Count != 0 ? _bounds.BoundsAt(controlFlow, adds) : new Dictionary<int, ImmutableHashSet<ArrayIndexBound>>();
    }

    private RuntimeIntrinsic? Intrinsic(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call && _calledMethods.Resolve(instruction) is { } callee &&
        _intrinsics.TryGetIntrinsic(callee.Definition.Key, out var intrinsic)
            ? intrinsic
            : null;

    // A value a block starts with on its stack is non-null when every block entering it, each planned already, left a
    // non-null one there: a stack slot carries its value along each edge, as an element's address does past the check
    // of an index read between it and its store. Anything else is unknown.
    private static List<Origin> Entry(ValidatedControlFlowGraph controlFlow, BasicBlock block, Dictionary<int, List<Origin>> exits)
    {
        // Only reached blocks are planned, and the validator records the stack each of their instructions starts with.
        var depth = controlFlow.InstructionEntryStacks[block.Instructions[0].Offset].Length;
        var entry = Enumerable.Repeat(Origin.Unknown, depth).ToList();
        var predecessors = controlFlow.Graph.Predecessors[block.Index];
        if (depth == 0 || predecessors.Length == 0 ||
            predecessors.Any(predecessor => !exits.TryGetValue(predecessor, out var exit) || exit.Count != depth))
        {
            return entry;
        }
        for (var slot = 0; slot < depth; slot++)
        {
            if (predecessors.All(predecessor => exits[predecessor][slot].Kind == OriginKind.NonNull)) entry[slot] = Origin.NonNull;
        }
        return entry;
    }

    // The addresses a block starts knowing reached, and the values its slots hold: those its one predecessor had by its
    // end, where no finally runs on the way (a leave that exits one has its target entered from the finally's end too).
    // Blocks are planned in order and only a planned predecessor counts, so the method's entry, which control enters
    // from outside, and a handler's first block, which only its own later blocks branch to, start knowing nothing.
    private static (AddressWitnesses Witnesses, StoredValues Values) Reached(
        ControlFlowGraph graph, BasicBlock block, Dictionary<int, (AddressWitnesses Witnesses, StoredValues Values)> reached) =>
        graph.Predecessors[block.Index] is [var predecessor] && graph.FinallyPredecessors[block.Index].IsEmpty &&
        reached.TryGetValue(predecessor, out var exit)
            ? exit
            : (AddressWitnesses.Empty, StoredValues.Empty);

    private List<Origin> PlanBlock(ValidatedControlFlowGraph controlFlow, BasicBlock block, PlanState state, List<Origin> origins,
        BlockState local)
    {
        for (var index = 0; index < block.Instructions.Length; index++)
        {
            var instruction = block.Instructions[index];
            if (!controlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack))
            {
                origins.Clear();
                continue;
            }
            if (origins.Count != stack.Length)
            {
                origins.Clear();
                origins.AddRange(Enumerable.Repeat(Origin.Unknown, stack.Length));
            }
            // An unaligned access is not checked, so it needs no proof and gives none.
            var depths = CilAddressAccesses.IsUnaligned(block.Instructions, index) ? [] : CilAddressAccesses.Depths(instruction.Operation)
                .Where(depth => stack[^depth] == CliValueKind.ManagedAddress)
                .ToArray();
            if (depths.Length != 0)
            {
                Classify(block.Index, instruction.Offset, depths.Select(depth => Proven(origins[^depth], local.Witnesses)), state);
                // An access through a null address throws, so past it the slot it read holds a non-null one.
                foreach (var depth in depths)
                {
                    // A slot this block stored holds the address the access went through, now known non-null, as a
                    // ref local foreach sets is read for each field.
                    if (origins[^depth] is { Kind: OriginKind.Stored, Slot: var written })
                    {
                        local.Stored[written] = Origin.NonNull;
                        continue;
                    }
                    if (origins[^depth] is not { Kind: OriginKind.Loaded, Slot: var slot }) continue;
                    local.Dereferenced.Add(slot);
                    ShowNonNull(state, slot, block.Index);
                }
                if (Reaches(instruction))
                {
                    foreach (var depth in depths)
                    {
                        if (origins[^depth].Value is { } address) local.Witnesses = local.Witnesses.With(address);
                    }
                }
            }
            // A load's value is the slot's, where it is a native int, an address or an int32 (the next instruction's stack
            // shows which). Where an int32 is narrower than an address, its uses drop it unless it is a constant
            // (Native, the conversions), since its arithmetic wraps at 2^32.
            var pushed = instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument && index + 1 < block.Instructions.Length &&
                controlFlow.InstructionEntryStacks.TryGetValue(block.Instructions[index + 1].Offset, out var after) && after.Length != 0
                    ? after[^1]
                    : (CliValueKind?)null;
            Track(instruction, stack, pushed, origins, local, block.Index, state);
        }
        return origins;
    }

    // An address an access before it reached, the same slots' value up to 64 KiB below, is non-null.
    private static Origin Proven(Origin address, AddressWitnesses witnesses) =>
        address.Kind != OriginKind.NonNull && address.Value is { } value && !witnesses.IsEmpty && witnesses.Proves(value)
            ? Origin.NonNull
            : address;

    // An access that shows its address reached: one that reads or writes bytes at the address itself, of a type that has
    // some, a primitive (a native int too) or a vector. A field's access reads past the address it checks, and a type of
    // unknown size may have no bytes to read.
    private static bool Reaches(CilInstruction instruction) =>
        instruction.Operation is CilOperation.LoadObject or CilOperation.StoreObject or CilOperation.InitializeObject or
            CilOperation.CopyObject &&
        ((CilOperand.TypeIdentity)instruction.Operand!).Value is var type &&
        (KnownSizeRewriter.Size(type) is not null || type.CanonicalName is "primitive:nativeint" or "primitive:nativeuint");

    private static void Classify(int block, int offset, IEnumerable<Origin> addresses, PlanState state)
    {
        var slots = new List<Slot>();
        foreach (var address in addresses)
        {
            switch (address.Kind)
            {
                case OriginKind.NonNull:
                    continue;
                case OriginKind.Loaded:
                    slots.Add(address.Slot);
                    continue;
                default:
                    return;
            }
        }
        if (slots.Count == 0) state.Proven.Add(offset);
        else state.Unproven.Add((block, offset, slots));
    }

    // At the method's start, where no branch enters, each argument no caller passes null holds what its callers passed:
    // the block starts as if it had dereferenced each.
    private static void Seed(BlockState local, int block, PlanState state)
    {
        foreach (var argument in state.NonNullArguments)
        {
            var slot = new Slot(true, argument);
            local.Dereferenced.Add(slot);
            ShowNonNull(state, slot, block);
        }
    }

    private static void ShowNonNull(PlanState state, Slot slot, int block) =>
        (CollectionsMarshal.GetValueRefOrAddDefault(state.ShownNonNull, slot, out _) ??= []).Add(block);

    // The blocks a slot holds a non-null address on entry to, found once per slot: none unless every store of it is of a
    // non-null one.
    private static StrictlyDominatedBlocks? Below(Slot slot, DominatorTreeWalk walk, Dictionary<Slot, StrictlyDominatedBlocks?> below,
        PlanState state)
    {
        if (below.TryGetValue(slot, out var known)) return known;
        var stores = state.Stores.GetValueOrDefault(slot);
        return below[slot] = state.ShownNonNull.TryGetValue(slot, out var blocks) && state.NonNullStores.GetValueOrDefault(slot) == stores
            ? StrictlyDominatedBlocks.Of(walk, blocks)
            : null;
    }

    private void Track(
        CilInstruction instruction,
        ImmutableArray<CliValueKind> stack,
        CliValueKind? pushed,
        List<Origin> origins,
        BlockState local,
        int block,
        PlanState state)
    {
        // A branch only pops its operands; the values beneath them go on to the block it enters. The tracked stack is as
        // deep as the validated one at each instruction (PlanBlock), so the operands are there.
        if (BranchOperands(instruction.Operation) is { } operands)
        {
            origins.RemoveRange(origins.Count - operands, operands);
            return;
        }
        if (_stackEffects.Resolve(instruction) is not var (pops, pushes))
        {
            // An instruction this does not follow ends what the tracked stack can say.
            origins.Clear();
            return;
        }
        switch (instruction.Operation)
        {
            case CilOperation.LoadLocal or CilOperation.LoadArgument:
                var loaded = Loaded(instruction);
                if (state.Exposed.Contains(loaded))
                {
                    origins.Add(Origin.Unknown);
                    return;
                }
                var origin = local.Stored.TryGetValue(loaded, out var held)
                    ? held.Kind == OriginKind.NonNull ? held : new Origin(OriginKind.Stored, loaded)
                    : local.Dereferenced.Contains(loaded) || HoldsNonNull(loaded, state) ? Origin.NonNull
                    : new Origin(OriginKind.Loaded, loaded);
                origins.Add(origin with
                {
                    Source = loaded,
                    Value = (pushed is { } kind ? local.Values.Of(loaded, kind) : null) ?? (pushed is CliValueKind.NativeInt or CliValueKind.ManagedAddress or CliValueKind.I4
                        ? LinearValue.Of(loaded)
                        : null),
                });
                return;
            case CilOperation.StoreLocal or CilOperation.StoreArgument:
                var slot = Stored(instruction)!.Value;
                var value = origins[^1];
                origins.RemoveAt(origins.Count - 1);
                var nonNull = value.Kind == OriginKind.NonNull && !state.Exposed.Contains(slot);
                // A stored value's linear value is in the slots' values at the store, so it does not go with it.
                local.Stored[slot] = nonNull ? value with { Value = null, Source = null, Data = null } : Origin.Unknown;
                local.Dereferenced.Remove(slot);
                if (nonNull)
                {
                    state.NonNullStores[slot] = state.NonNullStores.GetValueOrDefault(slot) + 1;
                    ShowNonNull(state, slot, block);
                }
                // The slot's new value as its old one plus a constant, where the store is of that (i += k).
                Int128? shift = value.Value is { } next && next.Terms == LinearValue.Of(slot).Terms ? next.Constant : null;
                local.Witnesses = shift is { } by ? local.Witnesses.Shifted(slot, by) : local.Witnesses.Without(slot);
                local.Values = local.Values.Stored(slot, value.Value, stack[^1], shift);
                // A value loaded from the slot before the store still holds the old one.
                for (var index = 0; index < origins.Count; index++)
                {
                    if (origins[index] is { Kind: OriginKind.Loaded or OriginKind.Stored } old && old.Slot == slot)
                    {
                        origins[index] = Origin.Unknown;
                    }
                    else if (origins[index].Value is { } earlier && earlier.Mentions(slot))
                    {
                        origins[index] = origins[index] with { Value = shift is { } moved ? earlier.Shifted(slot, moved) : null };
                    }
                }
                return;
            case CilOperation.Duplicate:
                origins.Add(origins[^1]);
                return;
        }
        var result = Pushed(instruction, origins, state) with { Value = pushes == 1 ? Symbolic(instruction, stack, origins) : null };
        origins.RemoveRange(origins.Count - pops, pops);
        for (var push = 0; push < pushes; push++) origins.Add(result);
    }

    // What an instruction's result is: the address of a local, argument, static, array element (of any rank: the
    // element address checks its array and indices) or field, or of the value a box holds, is never null; Unsafe's
    // retyping keeps its address's; an array's data reference is never null,
    // the call having checked the array, nor is an address NonZeroAddress marks, which loop versioning's test covered.
    // Offsetting does not keep it: an access throws where the address it computes is 0, which an offset from a non-null
    // address can reach, unless the address is in a static's initial data and the offset stays in what is left of it.
    private Origin Pushed(CilInstruction instruction, List<Origin> origins, PlanState state)
    {
        switch (instruction.Operation)
        {
            case CilOperation.LoadStaticFieldAddress when Room(instruction) is { } room:
                return Origin.Within(room);
            case var operation when NonNullAddresses.Pushes(operation):
                return Origin.NonNull;
            case CilOperation.Call when _calledMethods.Resolve(instruction) is { } callee &&
                _intrinsics.TryGetIntrinsic(callee.Definition.Key, out var intrinsic):
                var parameters = callee.Signature.ParameterTypes.Length;
                return intrinsic switch
                {
                    RuntimeIntrinsic.GetArrayDataReference when callee.MethodArguments is [var element] && origins.Count >= 1 &&
                        origins[^1].Source is { } array =>
                        Origin.NonNull with { Data = new ArrayData(array, element) },
                    RuntimeIntrinsic.GetArrayDataReference or RuntimeIntrinsic.NonZeroAddress => Origin.NonNull,
                    RuntimeIntrinsic.UnsafeAs or RuntimeIntrinsic.UnsafeAsRefManaged when parameters >= 1 && origins.Count >= parameters &&
                        origins[^parameters].Kind == OriginKind.NonNull => origins[^parameters] with { Source = null, Data = null },
                    // An element of a slot's array at an index a slot holds below its length, stepping by its element type.
                    RuntimeIntrinsic.UnsafeAdd when origins.Count >= 2 && origins[^2].Data is { } data &&
                        callee.MethodArguments is [var element] && data.Element.Equals(element) &&
                        origins[^1].Source is { } index && state.Bounds.TryGetValue(instruction.Offset, out var holding) &&
                        holding.Contains(new ArrayIndexBound(data.Array, index)) => Origin.NonNull,
                    RuntimeIntrinsic.UnsafeAdd or RuntimeIntrinsic.UnsafeAddByteOffset when origins.Count >= 2 &&
                        origins[^2] is { Kind: OriginKind.NonNull, Room: var room } &&
                        state.Offsets.TryGetValue(instruction.Offset, out var furthest) && furthest < room =>
                        Origin.Within(room - furthest),
                    _ => Origin.Unknown,
                };
            default:
                return Origin.Unknown;
        }
    }

    // The linear value an instruction pushes, where it computes one in native-width arithmetic from values that have one:
    // a constant; a native int's or address's add, subtraction, or multiplication by a constant; and Unsafe's offsetting
    // of an address by elements of a known size or by bytes, and its retyping. Each is exact modulo 2^N on both targets.
    // On wasm64 an int32 joins only as a constant of at least 0, which widens to the same value either way, and conv.i
    // widens any int32 constant by its sign; an int32 add is not followed there, as it wraps at 32 bits where wasm64's
    // addresses do not. On wasm32 an int32 is native width, and followed as a native int is.
    private LinearValue? Symbolic(CilInstruction instruction, ImmutableArray<CliValueKind> stack, List<Origin> origins)
    {
        switch (instruction.Operation)
        {
            case CilOperation.LoadInt32:
                return LinearValue.Of(((CilOperand.ConstantI4)instruction.Operand!).Value);
            case CilOperation.LoadInt64:
                return LinearValue.Of(((CilOperand.ConstantI8)instruction.Operand!).Value);
            case CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt when origins[^1].Value is { } converted:
                // An int64 constant narrows to wasm32's width as the arithmetic modulo 2^32 does; conv.u widens a
                // negative int32 constant to another value on wasm64.
                return stack[^1] switch
                {
                    CliValueKind.NativeInt => converted,
                    CliValueKind.I4 when _int32IsNative => converted,
                    CliValueKind.I8 when converted.IsConstant => converted,
                    CliValueKind.I4 when converted.IsConstant &&
                        (instruction.Operation == CilOperation.ConvertNativeInt || converted.Constant >= 0) => converted,
                    _ => null,
                };
            case CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply
                when (_int32IsNative || stack[^2] != CliValueKind.I4 || stack[^1] != CliValueKind.I4) &&
                    Native(origins[^2].Value, stack[^2]) is { } left && Native(origins[^1].Value, stack[^1]) is { } right:
                return instruction.Operation switch
                {
                    CilOperation.Add => left.Plus(right),
                    CilOperation.Subtract => left.Plus(right.Negated()),
                    _ => right.IsConstant ? left.Times(right.Constant) : left.IsConstant ? right.Times(left.Constant) : null,
                };
            case CilOperation.Call when _calledMethods.Resolve(instruction) is { } callee &&
                _intrinsics.TryGetIntrinsic(callee.Definition.Key, out var intrinsic):
                return (intrinsic, callee.Signature.ParameterTypes) switch
                {
                    (RuntimeIntrinsic.UnsafeAs or RuntimeIntrinsic.UnsafeAsRefManaged, [CliValueKind.ManagedAddress]) => origins[^1].Value,
                    (RuntimeIntrinsic.UnsafeAdd, [CliValueKind.ManagedAddress, var kind]) when callee.MethodArguments is [var element] &&
                        KnownSizeRewriter.Size(element) is int size && size > 0 =>
                        Offset(origins[^2].Value, Native(origins[^1].Value, kind), size),
                    (RuntimeIntrinsic.UnsafeAddByteOffset, [CliValueKind.ManagedAddress, var kind]) =>
                        Offset(origins[^2].Value, Native(origins[^1].Value, kind), 1),
                    _ => null,
                };
            default:
                return null;
        }
    }

    // An operand of native-width arithmetic: a native int's or an address's value, or an int32's, any on wasm32 and a
    // constant of at least 0 on wasm64.
    private LinearValue? Native(LinearValue? value, CliValueKind kind) => kind switch
    {
        CliValueKind.NativeInt or CliValueKind.ManagedAddress => value,
        CliValueKind.I4 when _int32IsNative => value,
        CliValueKind.I4 when value is { IsConstant: true } constant && constant.Constant >= 0 => value,
        _ => null,
    };

    private static LinearValue? Offset(LinearValue? address, LinearValue? index, int size) =>
        address is { } from && index?.Times(size) is { } bytes ? from.Plus(bytes) : null;

    private static int? BranchOperands(CilOperation operation) => operation switch
    {
        CilOperation.Branch => 0,
        CilOperation.BranchIfTrue or CilOperation.BranchIfFalse => 1,
        >= CilOperation.BranchIfEqual and <= CilOperation.BranchIfLessThanOrEqualUnsigned => 2,
        _ => null,
    };

    // The argument or local an ldarg or ldloc reads.
    private static Slot Loaded(CilInstruction instruction) =>
        new(instruction.Operation == CilOperation.LoadArgument, ((CilOperand.Index)instruction.Operand!).Value);

    private static Slot? Stored(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index local } => new(false, local.Value),
        { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index argument } => new(true, argument.Value),
        _ => null,
    };

    // Whether the slot is an argument no caller passes null that the method never stores (Track has excluded one whose
    // address the method takes): it holds what every caller passed throughout.
    private static bool HoldsNonNull(Slot slot, PlanState state) =>
        slot.IsArgument && state.NonNullArguments.Contains(slot.Index) && !state.Stores.ContainsKey(slot);

    private sealed class PlanState(HashSet<Slot> exposed, Dictionary<Slot, int> stores, Dictionary<int, Int128> offsets,
        IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> bounds, ImmutableHashSet<int> nonNullArguments)
    {
        public HashSet<Slot> Exposed { get; } = exposed;
        // The arguments no caller passes null.
        public ImmutableHashSet<int> NonNullArguments { get; } = nonNullArguments;
        // The furthest each Unsafe offsetting a range bounds goes, in bytes, by the call's offset.
        public Dictionary<int, Int128> Offsets { get; } = offsets;
        // The array index bounds where each Unsafe.Add starts, by the call's offset.
        public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Bounds { get; } = bounds;
        // How many instructions store each slot.
        public Dictionary<Slot, int> Stores { get; } = stores;
        public ImmutableHashSet<int>.Builder Proven { get; } = ImmutableHashSet.CreateBuilder<int>();
        // How many instructions store a non-null address to each slot.
        public Dictionary<Slot, int> NonNullStores { get; } = [];
        // The blocks that dereferenced each slot's address or stored a non-null one to it.
        public Dictionary<Slot, List<int>> ShownNonNull { get; } = [];
        // Accesses whose addresses are non-null or slots loaded before their block stored them.
        public List<(int Block, int Offset, List<Slot> Slots)> Unproven { get; } = [];
    }

    // What a block has learned so far: what it last stored to each slot, the slots it dereferenced since, and the
    // addresses its accesses reached.
    private sealed class BlockState(AddressWitnesses witnesses, StoredValues values)
    {
        public Dictionary<Slot, Origin> Stored { get; } = [];
        public HashSet<Slot> Dereferenced { get; } = [];
        public AddressWitnesses Witnesses { get; set; } = witnesses;
        public StoredValues Values { get; set; } = values;
    }

    private enum OriginKind
    {
        Unknown,
        NonNull,
        // A local or argument the block has not stored or dereferenced.
        Loaded,
        // A local or argument the block stored a value not known non-null to.
        Stored,
    }

    // The data reference of the array a slot holds, whose elements are of Element's type.
    private readonly record struct ArrayData(Slot Array, CliTypeIdentity Element);

    // Room: for a non-null address in a static's initial data, the bytes from it to the data's end (0 when unknown).
    // Value: the value as a linear value of the slots, where it is followed.
    // Source: the slot the block read this value from. Data: for a non-null address, the data reference of the array
    // a slot held, of its element type. Neither says the slot still holds it: a store of the slot ends every bound on it
    // for the rest of the block, so a value read before the store never meets a bound (Pushed).
    private readonly record struct Origin(
        OriginKind Kind,
        Slot Slot,
        Int128 Room = default,
        LinearValue? Value = null,
        Slot? Source = null,
        ArrayData? Data = null)
    {
        public static Origin Unknown => default;
        public static Origin NonNull => new(OriginKind.NonNull, default);

        public static Origin Within(Int128 room) => new(OriginKind.NonNull, default, room);
    }
}
