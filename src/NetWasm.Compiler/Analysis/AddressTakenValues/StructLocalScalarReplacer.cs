// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using Field = NetWasm.Compiler.Analysis.AddressTakenValues.StructField;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface IStructLocalScalarReplacer
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A struct local whose address is only taken to read, write or clear its
// fields, as inlined constructors, operators and accessors leave it, becomes a
// local per field, which needs no value-frame storage and stays in registers.
// Copies between two such locals copy field by field, also when other work
// comes between that leaves the source alone, as an inlined call's argument
// spill or an argument's expression evaluated after the struct puts it; any
// other whole load or store goes through one temporary of the struct type. A
// store to a narrow field truncates, and the field's local keeps what it is
// given (ImplicitCoercionRewriter fits only the stores the IL had to their
// types), so it gains the conversion. A whole load whose dups a deconstruction's
// field reads take reads the field locals instead. A field read of a whole load,
// directly or through those dups, reads the field's local only when nothing
// between the two stores the local or pushes its address: the value is the one
// the load took, so past such a write the load stays whole (through the
// temporary), and a deconstruction's copies keep the local whole. A whole
// store straight from memory, as a foreach's element copy out of an array or a span is or a struct's
// unbox.any reads it out of its box, loads only the fields the local's reads need
// from the element's or the box's address, and no temporary. A struct of declared size is split only when its whole value is
// never read again, which is the only way its padding could be seen. A struct
// argument whose address is taken, as an inlined call on a span parameter
// takes it, is split as a local the method copies it into on entry, where it
// splits. A struct field, as an enumerator's span, becomes a local of its own
// struct type, which the next round splits in its turn, and a by-reference
// local that holds the address of a local or of its field at every load, as an
// inlined call's spill of its receiver, is that address. An address pushed before
// a join and taken past it, as an inlined callee's branches leave the address its
// caller pushed under them, is followed there when every path brings it and its
// access is all that takes it (StackValueOrigins). .NET's JIT promotes
// struct locals and arguments the same way.
internal sealed class StructLocalScalarReplacer(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IControlFlowNaturalLoopAnalyzer loops,
    IStructSplitShapes shapes,
    IFieldRepository fields,
    INullableTypeResolver nullableTypes,
    IVectorLaneFields lanes,
    IStructLocalJoinFinder joins,
    IStructJoinSplitConstraint joinSplits,
    IStackDepthFitter depths,
    IByReferenceAddressHolders holders,
    IStackValueOriginAnalysis origins,
    bool enabled) : IStructLocalScalarReplacer
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IControlFlowNaturalLoopAnalyzer _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IStructSplitShapes _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ??
        throw new ArgumentNullException(nameof(nullableTypes));
    private readonly IVectorLaneFields _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));
    private readonly IStructLocalJoinFinder _joins = joins ?? throw new ArgumentNullException(nameof(joins));
    private readonly IStructJoinSplitConstraint _joinSplits = joinSplits ??
        throw new ArgumentNullException(nameof(joinSplits));
    private readonly IStackDepthFitter _depths = depths ?? throw new ArgumentNullException(nameof(depths));
    private readonly IByReferenceAddressHolders _holders = holders ?? throw new ArgumentNullException(nameof(holders));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        var temporaries = new HashSet<int>();
        var rewritten = Promote(body, temporaries, out var nested);
        // A struct field's local is a struct local in its turn: another round splits it, with what its split lets go.
        // Temporaries hold whole values the split built and stay as they are, so each round splits a struct nested
        // less deeply than one the round before did, and the rounds end.
        while (nested) rewritten = Split(rewritten, temporaries, out _, out nested);
        return rewritten;
    }

    // The entry copy costs a copy of each argument that stays whole, so only those that split keep it.
    private CilMethodBody Promote(CilMethodBody body, HashSet<int> temporaries, out bool nested)
    {
        var arguments = AddressedStructArguments(body);
        if (arguments.Length != 0)
        {
            var promoted = Split(WithArgumentLocals(body, arguments), temporaries, out var split, out nested);
            var kept = arguments.Where((_, index) => split.Contains(body.Locals.Length + index)).ToImmutableArray();
            if (kept.Length == arguments.Length) return promoted;
            temporaries.Clear();
            if (kept.Length != 0) return Split(WithArgumentLocals(body, kept), temporaries, out _, out nested);
        }
        return Split(body, temporaries, out _, out nested);
    }

    // The arguments past this whose address is taken and whose type splits.
    private ImmutableArray<(int Argument, CliTypeIdentity Type)> AddressedStructArguments(CilMethodBody body)
    {
        var parameters = (body.MethodInstance?.Signature ?? body.Method.Signature).ParameterSignatureTypes;
        var first = body.Method.FirstParameterArgument;
        return
        [
            .. body.Instructions
                // Every struct argument, not only addressed ones: a split one is read from its fields,
                // which the convention passes as parameters.
                .Select(instruction => instruction is
                {
                    Operation: CilOperation.LoadArgumentAddress or CilOperation.LoadArgument or CilOperation.StoreArgument,
                    Operand: CilOperand.Index { Value: var argument },
                } && argument >= first && argument - first < parameters.Length ? argument : -1)
                .Where(argument => argument >= 0)
                .Distinct()
                .Order()
                .Select(argument => (argument, parameters[argument - first]))
                .Where(argument => Fields(argument.Item2, out _) is not null),
        ];
    }

    // The body with each of the arguments in a new local, after the locals it
    // has, that it is copied into on entry and read, written and addressed in
    // place of the argument. The copy reads the argument through its address,
    // as a whole store from memory, so the split loads each field from it.
    private static CilMethodBody WithArgumentLocals(
        CilMethodBody body,
        ImmutableArray<(int Argument, CliTypeIdentity Type)> arguments)
    {
        var locals = arguments
            .Select((argument, index) => KeyValuePair.Create(argument.Argument, body.Locals.Length + index))
            .ToDictionary();
        var replacements = body.Instructions
            .Select(instruction => new List<CilInstruction>
            {
                instruction is { Operand: CilOperand.Index { Value: var argument } } &&
                    locals.TryGetValue(argument, out var local) &&
                    instruction.Operation switch
                    {
                        CilOperation.LoadArgument => CilOperation.LoadLocal,
                        CilOperation.LoadArgumentAddress => CilOperation.LoadLocalAddress,
                        CilOperation.StoreArgument => CilOperation.StoreLocal,
                        _ => (CilOperation?)null,
                    } is { } operation
                    ? instruction with { Operation = operation, Operand = new CilOperand.Index(local) }
                    : instruction,
            })
            .ToArray();
        var entry = arguments.SelectMany(argument => new[]
        {
            Synthetic(CilOperation.LoadArgumentAddress, new CilOperand.Index(argument.Argument)),
            Synthetic(CilOperation.LoadObject, new CilOperand.TypeIdentity(argument.Type)),
            Local(CilOperation.StoreLocal, locals[argument.Argument]),
        });
        return RenumberedInstructions.Splice(body, replacements, [.. entry]) with
        {
            Locals = body.Locals.AddRange(arguments.Select(argument => argument.Type.StackKind)),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(arguments.Select(argument => argument.Type)),
        };
    }

    // Temporaries: the locals earlier rounds built whole values in, which are no candidates; nested: whether a split
    // local has a struct field, whose local the next round may split. A first attempt that keeps a candidate with a
    // struct field whole is followed by a second that plans without those candidates (see the end of the attempt). The
    // second splices whatever it plans, also when it keeps another such candidate whole: a candidate that stays whole
    // keeps its memory and loses its plans, so splicing around it is sound, and planning without it only lets the
    // others read from that memory. So there are at most two attempts, each linear in the method.
    private CilMethodBody Split(CilMethodBody body, HashSet<int> temporaries, out HashSet<int> split, out bool nested)
    {
        var first = Split(body, temporaries, [], firstAttempt: true, out split, out nested, out var keptWhole);
        return keptWhole.Count == 0
            ? first
            : Split(body, temporaries, keptWhole, firstAttempt: false, out split, out nested, out _);
    }

    // LeftOut: the struct locals with a struct field the first attempt planned but kept whole, which are no candidates
    // either; keptWhole: the first attempt's such locals. A first attempt with any splits nothing and returns the body.
    private CilMethodBody Split(CilMethodBody body, HashSet<int> temporaries, HashSet<int> leftOut, bool firstAttempt,
        out HashSet<int> split, out bool nested, out HashSet<int> keptWhole)
    {
        split = [];
        nested = false;
        keptWhole = [];
        var layouts = new Dictionary<int, ImmutableArray<Field>>();
        var sized = new HashSet<int>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } &&
                (uint)local < (uint)body.LocalSignatureTypes.Length && !layouts.ContainsKey(local) && !temporaries.Contains(local) &&
                !leftOut.Contains(local) && Fields(body.LocalSignatureTypes[local], out var declaredSize) is { } localFields)
            {
                layouts.Add(local, localFields);
                if (declaredSize) sized.Add(local);
            }
        }
        // A struct local only stored and loaded whole, as a method's return local is (Roslyn stores each returned value
        // into it before a leave and loads it for the one ret), splits when a candidate's value is copied into it.
        var copyOnly = new HashSet<int>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction is { Operation: CilOperation.StoreLocal or CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } &&
                (uint)local < (uint)body.LocalSignatureTypes.Length && !layouts.ContainsKey(local) && !temporaries.Contains(local) &&
                !leftOut.Contains(local) && Fields(body.LocalSignatureTypes[local], out var declaredSize) is { } localFields &&
                !declaredSize)
            {
                layouts.Add(local, localFields);
                copyOnly.Add(local);
            }
        }
        if (layouts.Count == 0) return body;

        var graph = _graphs.Build(body);
        var validated = _stacks.Validate(graph);
        var entryStacks = validated.InstructionEntryStacks;
        var producers = new StackSlotProducers(body, entryStacks);
        // Where the values that leave a block go, analyzed only once an access's walk back stops at a block's entry or
        // a candidate's address leaves its block.
        StackValueOrigins? origins = null;
        var instructions = body.Instructions;
        var plans = new Dictionary<int, Plan>();
        // The instructions that push a candidate's address, ldloca and the dup
        // of one, and how many of the addresses they push a planned consumer takes.
        var addresses = new Dictionary<int, int>();
        // The instructions that push a field's address, its ldflda and the dup
        // of one, counted the same way.
        var fieldAddresses = new Dictionary<int, FieldAddress>();
        var consumed = new Dictionary<int, int>();
        var accessed = new HashSet<int>();
        // The dups of a candidate's whole value, as a deconstruction chains them,
        // with the load they copy, and the instructions that take their copies.
        var wholeDuplicates = new Dictionary<int, (int Load, int Local)>();
        var duplicateConsumers = new HashSet<(int Consumer, int Duplicate)>();
        // The by-reference locals that hold one address at every load, and what their store took: a candidate's address,
        // which each load then pushes as its ldloca does, or the address of a candidate's field, which each load pushes
        // as the field's ldflda does (the local keeps holding the field local's address).
        var holders = _holders.Find(body, graph);
        var heldLocals = new Dictionary<int, int>();
        var heldFields = new Dictionary<int, FieldAddress>();
        // The last instruction so far that stores a candidate or pushes its address or a field's (its ldloca, or a load
        // of a by-reference local holding one), the only ways to write it. A whole load's value is what the local held
        // at the load, so its field read may read the field's local only when none comes between the two; one that
        // does pushes its address or the value above the loaded one, so it runs between them in the block.
        var lastWrites = new Dictionary<int, int>();
        // The candidates a deconstruction's dups copy whole and that are written before one of the copies' field reads.
        var writtenUnderDuplicates = new HashSet<int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (!entryStacks.TryGetValue(instruction.Offset, out var stack))
            {
                continue;
            }
            if (instruction is { Operation: CilOperation.StoreLocal or CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var touched } } &&
                layouts.ContainsKey(touched))
            {
                lastWrites[touched] = index;
            }
            if (instruction is { Operation: CilOperation.StoreLocal or CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var holder } } &&
                holders.ContainsKey(holder))
            {
                // The one store comes before every load. Its address may come from before a join, as an inlined
                // callee's by-reference parameter does when a conditional computes another argument.
                if (instruction.Operation == CilOperation.StoreLocal)
                {
                    if ((producers.FindTop(index) ?? AcrossJoin(index, stack.Length - 1)) is { } stored)
                    {
                        if (addresses.TryGetValue(stored, out var storedLocal))
                        {
                            heldLocals[holder] = storedLocal;
                            consumed[stored] = consumed.GetValueOrDefault(stored) + 1;
                            plans[stored] = new Removed(storedLocal);
                            plans[index] = new Removed(storedLocal);
                        }
                        else if (fieldAddresses.TryGetValue(stored, out var storedField))
                        {
                            heldFields[holder] = storedField;
                            consumed[stored] = consumed.GetValueOrDefault(stored) + 1;
                        }
                    }
                }
                else if (heldLocals.TryGetValue(holder, out var heldLocal))
                {
                    addresses[index] = heldLocal;
                    lastWrites[heldLocal] = index;
                }
                else if (heldFields.TryGetValue(holder, out var heldField))
                {
                    fieldAddresses[index] = heldField;
                    lastWrites[heldField.Local] = index;
                }
                continue;
            }
            if (instruction is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var addressed } } &&
                layouts.ContainsKey(addressed))
            {
                addresses[index] = addressed;
                continue;
            }
            // A compound assignment to a field duplicates its address.
            if (instruction.Operation == CilOperation.Duplicate &&
                producers.FindTop(index) is { } duplicated && addresses.TryGetValue(duplicated, out var duplicatedLocal))
            {
                addresses[index] = duplicatedLocal;
                plans[duplicated] = new Removed(duplicatedLocal);
                plans[index] = new Removed(duplicatedLocal);
                consumed[duplicated] = consumed.GetValueOrDefault(duplicated) + 1;
                continue;
            }
            if (instruction.Operation == CilOperation.Duplicate &&
                producers.FindTop(index) is { } duplicatedField &&
                fieldAddresses.TryGetValue(duplicatedField, out var duplicatedAddress))
            {
                fieldAddresses[index] = duplicatedAddress;
                consumed[duplicatedField] = consumed.GetValueOrDefault(duplicatedField) + 1;
                continue;
            }
            var slot = instruction.Operation switch
            {
                CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.LoadObject or
                    CilOperation.InitializeObject or CilOperation.Pop => stack.Length - 1,
                CilOperation.StoreField or CilOperation.StoreObject => stack.Length - 2,
                _ => -1,
            };
            // A prefixed access keeps its memory semantics.
            if (slot < 0 || index > 0 && instructions[index - 1].Operation is CilOperation.Volatile or CilOperation.Unaligned ||
                (producers.Find(index, slot, duplicates: true) ?? AcrossJoin(index, slot)) is not { } producer)
            {
                continue;
            }
            // A field's address may only read, write or clear that field. Any
            // other use, such as Unsafe.Add or a callee, can reach the struct's
            // other fields, which a split no longer keeps beside it.
            if (fieldAddresses.TryGetValue(producer, out var fieldAddress))
            {
                if (AccessesField(instruction, fieldAddress.Field.Type))
                {
                    consumed[producer] = consumed.GetValueOrDefault(producer) + 1;
                }
                else if (VectorLane(instruction, fieldAddress.Field.Type) is { } lane)
                {
                    // A vector field's lane read or written by value stays within the field, and so does a lane's
                    // address that only its own reads and writes take.
                    consumed[producer] = consumed.GetValueOrDefault(producer) + 1;
                    if (instruction.Operation == CilOperation.LoadFieldAddress)
                    {
                        fieldAddresses[index] = new FieldAddress(fieldAddress.Local, lane);
                    }
                }
                else if (InnerField(instruction, fieldAddress.Field.Type) is { } inner)
                {
                    // A struct field's own fields are what its local, a struct local in its turn, reads and writes,
                    // and an inner field's address may only reach that field.
                    consumed[producer] = consumed.GetValueOrDefault(producer) + 1;
                    if (instruction.Operation == CilOperation.LoadFieldAddress)
                    {
                        fieldAddresses[index] = new FieldAddress(fieldAddress.Local, inner);
                    }
                }
                else if (instruction.Operation is CilOperation.LoadObject or CilOperation.StoreObject or CilOperation.InitializeObject &&
                    Operates(instruction, fieldAddress.Field.Type))
                {
                    // So is a struct field's whole value of its type; a scalar field's is the access above.
                    consumed[producer] = consumed.GetValueOrDefault(producer) + 1;
                }
                continue;
            }
            int local;
            bool address;
            if (instruction.Operation == CilOperation.LoadField &&
                instructions[producer].Operation == CilOperation.Duplicate &&
                WholeLoad(index, producer) is { } whole &&
                layouts.TryGetValue(whole.Local, out var wholeFields) &&
                FieldOf(wholeFields, instruction.Operand) is { } wholeField)
            {
                // A write between the whole load and this copy's read keeps the local whole: its dups are recorded
                // as taken, and the value they copy is the one loaded before the write.
                if (WrittenSince(whole.Local, whole.Load))
                {
                    writtenUnderDuplicates.Add(whole.Local);
                    continue;
                }
                plans[index] = new LoadField(whole.Local, wholeField);
                accessed.Add(whole.Local);
                continue;
            }
            if (addresses.TryGetValue(producer, out local))
            {
                address = true;
            }
            else if (instructions[producer] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } } &&
                layouts.ContainsKey(loaded))
            {
                local = loaded;
                address = false;
            }
            else
            {
                continue;
            }
            var localFields = layouts[local];
            var type = body.LocalSignatureTypes[local];
            // A value ldfld reads or pop drops; every other access takes the
            // address. A field of another type, as Unsafe.As reads one, or a
            // whole access of another type keeps the struct whole.
            Plan? plan = instruction.Operation switch
            {
                // A whole load's field read past a write to the local reads the value the load took: the load stays
                // whole, through a temporary, below.
                CilOperation.LoadField when !address && WrittenSince(local, producer) => null,
                CilOperation.LoadField =>
                    FieldOf(localFields, instruction.Operand) is { } field ? new LoadField(local, field) : null,
                _ when !address => null,
                CilOperation.LoadFieldAddress =>
                    FieldOf(localFields, instruction.Operand) is { } field ? new FieldAddress(local, field) : null,
                CilOperation.StoreField =>
                    FieldOf(localFields, instruction.Operand) is { } field &&
                        StoreConversion(field.Type, stack[^1]) is { } conversion
                        ? new StoreField(local, field, conversion)
                        : null,
                CilOperation.Pop => new Removed(local),
                _ when !Operates(instruction, type) => null,
                CilOperation.InitializeObject => new Clear(local),
                CilOperation.LoadObject => new LoadWhole(local),
                // Stobj of a value read whole from memory just before (a static field's, as
                // ArraySegment<T>.Empty is), which loads each field from the source's address.
                CilOperation.StoreObject when index > 0 && !plans.ContainsKey(index - 1) && !producers.Enters(index) &&
                    producers.FindTop(index) == index - 1 &&
                    entryStacks.TryGetValue(instructions[index - 1].Offset, out var storedStack) &&
                    IsMemorySource(instructions, index - 1, type, storedStack) => new StoreFromSource(local),
                // stobj, the last access the slot above takes.
                _ => new StoreWhole(local),
            };
            if (plan is null) continue;
            if (plan is StoreFromSource) plans[index - 1] = new SourceAddress(local);
            plans[producer] = new Removed(local);
            plans[index] = plan;
            if (address) consumed[producer] = consumed.GetValueOrDefault(producer) + 1;
            if (plan is FieldAddress pushed) fieldAddresses[index] = pushed;
            // A clear stores each field's zero, as a split local does.
            if (plan is LoadField or StoreField or FieldAddress or Clear) accessed.Add(local);
        }

        // A whole value read field by field through dups is gone once each dup's
        // two copies go to field reads or the next dup; one with another
        // consumer keeps the value whole.
        foreach (var (duplicate, (load, local)) in wholeDuplicates)
        {
            plans[duplicate] = new Removed(local);
            plans[load] = new Removed(local);
        }
        // Every address a candidate's ldloca or dup pushes must reach a planned
        // consumer, and every address of one of its fields an access to that
        // field, or the address escapes.
        var rejected = addresses
            .Concat(fieldAddresses.Select(pair => KeyValuePair.Create(pair.Key, pair.Value.Local)))
            .Where(pair => consumed.GetValueOrDefault(pair.Key) !=
                (instructions[pair.Key].Operation == CilOperation.Duplicate ? 2 : 1))
            .Select(pair => pair.Value)
            .Concat(wholeDuplicates
                .Where(pair => duplicateConsumers.Count(edge => edge.Duplicate == pair.Key) != 2)
                .Select(pair => pair.Value.Local))
            .Concat(AddressesLeavingBlocks(graph, instructions, entryStacks, producers, addresses, fieldAddresses, Accounted))
            .Concat(writtenUnderDuplicates)
            .ToHashSet();
        // Whether an instruction after the load stores the local or pushes its address or a field's.
        bool WrittenSince(int local, int load) => lastWrites.GetValueOrDefault(local, -1) > load;
        // The candidate's address or a field's that every path brings to the access past a join before it.
        int? AcrossJoin(int access, int slot) =>
            (origins ??= _origins.Analyze(validated)).Producer(access, slot) is { } pushed &&
            (addresses.ContainsKey(pushed) || fieldAddresses.ContainsKey(pushed))
                ? pushed
                : null;
        // Whether every instruction that takes the addresses the producer pushes, on every path, is known, and there are
        // as many as there are addresses: then the planned consumers counted for it are all of them.
        bool Accounted(int producer) =>
            (origins ??= _origins.Analyze(validated)).ConsumersOf(producer) is { } all &&
            all.Count == (instructions[producer].Operation == CilOperation.Duplicate ? 2 : 1);
        // Whether the instruction at `between`, which runs between a copy's load and its store, leaves the source as
        // the load saw it, so that copying field by field at the store reads the same value: it neither stores the
        // source nor pushes the source's address or a field's, by ldloca, ldflda or the load of a by-reference local
        // holding one, the only ways to write a split local. FindTop found the loaded value on the stack at the store,
        // so the instructions between run one after another, with no branch or entry among them and none of them
        // reading the value. The copy is field by field only when both locals split; with either kept whole, each side
        // loads or stores where the IL does.
        bool LeavesLocal(int between, int local) =>
            (instructions[between] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } ||
                stored != local) &&
            !(addresses.TryGetValue(between, out var address) && address == local) &&
            !(fieldAddresses.TryGetValue(between, out var field) && field.Local == local);
        // Whole loads and stores, and the copies between two candidates of one type.
        for (var index = 0; index < instructions.Length; index++)
        {
            if (plans.ContainsKey(index) ||
                instructions[index] is not { Operand: CilOperand.Index { Value: var local } } instruction ||
                !layouts.ContainsKey(local) ||
                !entryStacks.ContainsKey(instruction.Offset))
            {
                continue;
            }
            switch (instruction.Operation)
            {
                case CilOperation.LoadLocal:
                    // A whole value stored straight through a candidate's address, as an inlined out parameter's store
                    // leaves it (TryGetSpan's span), is a copy between the two, as a stloc of it is: field by field
                    // when both split, so neither stays whole for the other's sake. The whole store is a stobj of the
                    // target's type, so the value it takes from the load before it is of that type; with no other way
                    // into the stobj, that load is the value it stores.
                    if (plans.TryGetValue(index + 1, out var stored) && stored is StoreWhole { Local: var target } &&
                        !producers.Enters(index + 1))
                    {
                        plans[index] = new CopySource(local, target);
                        plans[index + 1] = new CopyTarget(local, target);
                    }
                    // A whole value stored straight into a field or an address of its own type, as a suspension saves
                    // an awaited value task into its frame, stores each of its fields there.
                    else if (index + 1 < instructions.Length && !plans.ContainsKey(index + 1) &&
                        entryStacks.ContainsKey(instructions[index + 1].Offset) && !producers.Enters(index + 1) &&
                        producers.FindTop(index + 1) == index &&
                        WholeDestination(instructions[index + 1], body.LocalSignatureTypes[local]) is { } destination)
                    {
                        plans[index] = new LoadInto(local);
                        plans[index + 1] = new StoreInto(local, destination.Field);
                    }
                    else
                    {
                        plans[index] = new LoadWhole(local);
                    }
                    break;
                case CilOperation.StoreLocal:
                    // A copy from another candidate, also when other work comes between that leaves the source
                    // alone (LeavesLocal): an inlined call's argument spill stores its arguments after loading them
                    // all, and an argument's expression, as span.BinarySearch(_value)'s field read, runs after the
                    // span's load.
                    if (producers.FindTop(index) is { } copied &&
                        plans.TryGetValue(copied, out var previous) &&
                        previous is LoadWhole { Local: var from } && from != local &&
                        body.LocalSignatureTypes[from].Equals(body.LocalSignatureTypes[local]) &&
                        !producers.Enters(index) &&
                        Enumerable.Range(copied + 1, index - copied - 1).All(between => LeavesLocal(between, from)))
                    {
                        plans[copied] = new CopySource(from, local);
                        plans[index] = new CopyTarget(from, local);
                    }
                    // A join of whole values, as an inlined conditional construction leaves one (AsSpan's empty span
                    // or the span it builds): each path copies its candidate into this one where it loaded it, and
                    // the join stores nothing.
                    else if (producers.Enters(index) && _joins.Find(instructions, index, producer =>
                        entryStacks.ContainsKey(instructions[producer].Offset) &&
                        plans.TryGetValue(producer, out var loaded) && loaded is LoadWhole { Local: var from } &&
                        from != local && body.LocalSignatureTypes[from].Equals(body.LocalSignatureTypes[local])) is { } sources)
                    {
                        foreach (var source in sources)
                        {
                            plans[source] = new JoinCopy(plans[source].Local, local);
                        }
                        plans[index] = new JoinStore(local);
                    }
                    else if (index > 0 && !plans.ContainsKey(index - 1) && !producers.Enters(index) &&
                        producers.FindTop(index) == index - 1 &&
                        entryStacks.TryGetValue(instructions[index - 1].Offset, out var sourceStack) &&
                        IsMemorySource(instructions, index - 1, body.LocalSignatureTypes[local], sourceStack))
                    {
                        plans[index - 1] = new SourceAddress(local);
                        plans[index] = new StoreFromSource(local);
                    }
                    else
                    {
                        plans[index] = new StoreWhole(local);
                    }
                    break;
            }
        }
        // A whole store of a call's result, which a call returning the value in results leaves in lanes.
        var callResultStores = plans
            .Where(pair => pair.Value is StoreWhole && !producers.Enters(pair.Key) &&
                producers.FindTop(pair.Key) is { } producer &&
                instructions[producer].Operation is CilOperation.Call or CilOperation.CallVirtual)
            .Select(pair => pair.Key)
            .ToHashSet();
        // A struct of declared size keeps bytes beyond its fields, which only
        // a whole read of the value could expose.
        // Each copy's target sits with its source.
        rejected.UnionWith(sized.Where(local => plans.Values.Any(plan => plan switch
        {
            LoadWhole load => load.Local == local,
            LoadInto load => load.Local == local,
            CopySource copy => copy.From == local || copy.To == local,
            _ => false,
        })));
        // A candidate whose whole value only goes into a join is used through the join's target.
        var joinSources = plans.Values.OfType<JoinCopy>().ToLookup(static copy => copy.To, static copy => copy.From);
        split = layouts.Keys.Where(local => !rejected.Contains(local) && (accessed.Contains(local) ||
            plans.Values.OfType<JoinCopy>().Any(copy => copy.From == local && accessed.Contains(copy.To)) ||
            copyOnly.Contains(local) && plans.Values.Any(plan => plan is CopyTarget { To: var to } && to == local ||
                plan is JoinStore { Local: var joined } && joined == local) ||
            // A local cleared or built only to be copied into or out of an accessed one (`initobj V; ldloc V; stloc W`)
            // splits with it, or the copy would be a transfer keeping both whole.
            plans.Values.Any(plan => plan is CopySource { From: var from, To: var into } && from == local && accessed.Contains(into) ||
                plan is CopyTarget { From: var source, To: var target } && target == local && accessed.Contains(source)))).ToHashSet();
        // So does each candidate along a chain of such copies, as an enumerator's span passes from an argument through its
        // constructor's parameter into the enumerator: each copy is then field by field.
        var copyEdges = plans.Values.OfType<CopySource>()
            .Where(copy => !rejected.Contains(copy.From) && !rejected.Contains(copy.To))
            .SelectMany(static copy => new[] { (copy.From, copy.To), (copy.To, copy.From) })
            .ToLookup(static edge => edge.Item1, static edge => edge.Item2);
        var chained = new Stack<int>(split);
        while (chained.TryPop(out var local))
        {
            foreach (var other in copyEdges[local])
            {
                if (split.Add(other)) chained.Push(other);
            }
        }
        _joinSplits.Apply(split, joinSources);
        if (split.Count != 0)
            KeepAmortizedTransfers(graph, instructions, plans, split, joinSources, callResultStores, body.LocalSignatureTypes);
        // A candidate with a struct field that stays whole is memory to the others, so the second attempt plans without
        // it: its plans would otherwise keep theirs from what its memory allows. An enumerator whose current value is a
        // struct, as a Dictionary's KeyValuePair is, is one: its address escapes to its MoveNext, and `var kv =
        // e.Current` then reads Current's fields from it, where a plan of Current as the enumerator's field kept kv
        // whole, copied out of the enumerator and into kv's slot for every element. A copy's target has a plan of its
        // own (CopyTarget), so each candidate a plan names is one a plan of its own names.
        if (firstAttempt)
        {
            var splitLocals = split;
            var planned = plans.Values.Select(static plan => plan.Local).ToHashSet();
            keptWhole = [.. layouts.Keys.Where(local => !splitLocals.Contains(local) && planned.Contains(local) &&
                layouts[local].Any(static field => field.Type.StackKind == CliValueKind.ValueType))];
            if (keptWhole.Count != 0)
            {
                split = [];
                return body;
            }
        }
        if (split.Count == 0) return body;
        nested = split.Any(local => layouts[local].Any(static field => field.Type.StackKind == CliValueKind.ValueType));
        return _depths.Fit(Splice(body, layouts, split, plans, callResultStores, temporaries));

        // The candidate's whole load a field read's dup copies, through the
        // chain of dups a deconstruction makes, recording who takes each copy.
        (int Load, int Local)? WholeLoad(int consumer, int duplicate)
        {
            var chain = new List<(int Consumer, int Duplicate)>();
            while (true)
            {
                chain.Add((consumer, duplicate));
                if (!entryStacks.TryGetValue(instructions[duplicate].Offset, out var duplicateStack) ||
                    producers.Find(duplicate, duplicateStack.Length - 1, duplicates: true) is not { } source)
                {
                    return null;
                }
                if (instructions[source].Operation == CilOperation.Duplicate)
                {
                    consumer = duplicate;
                    duplicate = source;
                    continue;
                }
                if (instructions[source] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } ||
                    !layouts.ContainsKey(local))
                {
                    return null;
                }
                foreach (var edge in chain)
                {
                    duplicateConsumers.Add(edge);
                    wholeDuplicates[edge.Duplicate] = (source, local);
                }
                return (source, local);
            }
        }
    }

    // Whether the whole load at the index is an argument of a call that follows it, with only pushes of
    // locals, arguments and constants between: a call taking the struct by its fields passes them from lanes.
    private bool ArgumentOfCall(ImmutableArray<CilInstruction> instructions, int index, CliTypeIdentity type)
    {
        // Only a struct the convention passes by its fields (at most four scalars, those of a struct field among them),
        // to a method with a body, with nothing between that branches, calls or could collect: the call then takes it
        // from lanes. A local of declared size read whole never splits (rejected above), so the type has no declared
        // size here, and a struct field declares none.
        if (_shapes.Shape(type) is { DeclaredSize: false, Leaves: > 4 }) return false;
        var above = 0;
        // A body ends with a return, a throw or a branch, none of which keeps lanes, so the walk ends inside it.
        for (var next = index + 1; ; next++)
        {
            var instruction = instructions[next];
            if (instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject)
            {
                // A call names its method instance by now.
                var called = ((CilOperand.MethodInstance)instruction.Operand).Value;
                var pops = called.CallStackEffect(instruction.Operation).Pops;
                return pops > above && !called.Definition.IsIntrinsic && called.Definition.HasManagedBody;
            }
            if (!KeepsLanes(instruction.Operation) || CilStackEffects.Of(instruction) is not { } effect ||
                effect.Pops > above)
            {
                return false;
            }
            above += effect.Pushes - effect.Pops;
        }
    }

    // Whether the instruction neither branches, calls, allocates, throws nor runs a class constructor.
    private static bool KeepsLanes(CilOperation operation) => operation is
        CilOperation.Nop or CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or CilOperation.StoreArgument or
        CilOperation.LoadLocal or CilOperation.LoadLocalAddress or CilOperation.StoreLocal or CilOperation.LoadInt32 or
        CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadVector128 or CilOperation.LoadNull or
        CilOperation.Duplicate or CilOperation.Pop or CilOperation.LoadField or CilOperation.LoadFieldAddress or
        CilOperation.StoreField or CilOperation.InitializeObject or
        CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.BitwiseAnd or
        CilOperation.BitwiseOr or CilOperation.BitwiseXor or CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or
        CilOperation.ShiftRightUnsigned or CilOperation.Negate or CilOperation.OnesComplement or
        CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or
        CilOperation.ConvertInt64Unsigned or CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or
        CilOperation.ConvertFloat32 or CilOperation.ConvertFloat64 or CilOperation.ConvertFloatUnsigned or
        CilOperation.ConvertNumeric or CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or
        CilOperation.CompareGreaterThanUnsigned or CilOperation.CompareLessThanSigned or
        CilOperation.CompareLessThanUnsigned or CilOperation.LoadArrayLength or CilOperation.Select or
        CilOperation.ShuffleConstant or CilOperation.ShufflePairConstant;

    // A whole load or store through the temporary copies the struct and every
    // field, so it pays off only where the fields are accessed in a loop it
    // sits outside of, as an enumerator assigned before the loop that moves it.
    // A struct copied out of an array on every iteration stays whole. Leaving
    // one local whole turns its copies with others into such transfers, and
    // keeps whole each join it is copied into (the join constraint), so the
    // two settle together.
    private void KeepAmortizedTransfers(
        ControlFlowGraph graph,
        ImmutableArray<CilInstruction> instructions,
        Dictionary<int, Plan> plans,
        HashSet<int> split,
        ILookup<int, int> joinSources,
        HashSet<int> callResultStores,
        ImmutableArray<CliTypeIdentity> localTypes)
    {
        var blocks = graph.Blocks
            .SelectMany(block => block.Instructions.Select(instruction => (instruction.Offset, block.Index)))
            .ToDictionary(pair => pair.Offset, pair => pair.Index);
        var loops = _loops.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        // Blocks partition the body, so each instruction has one.
        int Depth(int index) => loops.Count(loop => loop.Contains(blocks[instructions[index].Offset]));
        bool changed;
        do
        {
            changed = false;
            foreach (var local in split.ToArray())
            {
                var deepestAccess = plans
                    .Where(pair => pair.Value is LoadField or StoreField or FieldAddress && pair.Value.Local == local)
                    .Select(pair => Depth(pair.Key))
                    .DefaultIfEmpty(-1)
                    .Max();
                if (plans.Any(pair => Transfers(pair.Key, pair.Value, local) && Depth(pair.Key) >= deepestAccess))
                {
                    split.Remove(local);
                    changed = true;
                }
            }
            // A join target whose source stays whole stays whole with it, and its other sources then copy into a whole
            // value: the next round weighs those transfers too.
            var before = split.Count;
            _joinSplits.Apply(split, joinSources);
            changed |= split.Count != before;
        }
        while (changed);

        bool Transfers(int index, Plan plan, int local) => plan switch
        {
            // The ret's whole load builds the value field by field where the convention returns it.
            LoadWhole when index + 1 < instructions.Length && instructions[index + 1].Operation == CilOperation.Return => false,
            LoadWhole when ArgumentOfCall(instructions, index, localTypes[plan.Local]) => false,
            StoreWhole when callResultStores.Contains(index) => false,
            LoadWhole or StoreWhole => plan.Local == local,
            CopySource copy => copy.From == local && !split.Contains(copy.To),
            CopyTarget copy => copy.To == local && !split.Contains(copy.From),
            JoinCopy copy => copy.From == local && !split.Contains(copy.To),
            // A join target with a whole source is the join constraint's to keep whole, at the end of each round.
            _ => false,
        };
    }

    private ImmutableArray<Field>? Fields(CliTypeIdentity type, out bool declaredSize)
    {
        var shape = _shapes.Shape(type);
        declaredSize = shape?.DeclaredSize ?? false;
        return shape?.Fields;
    }

    // The field of the struct type an ldfld, stfld or ldflda names.
    private Field? InnerField(CilInstruction instruction, CliTypeIdentity type) =>
        instruction.Operation is CilOperation.LoadField or CilOperation.StoreField or CilOperation.LoadFieldAddress &&
        Fields(type, out _) is { } fields ? FieldOf(fields, instruction.Operand) : null;

    private static Field? FieldOf(ImmutableArray<Field> fields, CilOperand operand)
    {
        var key = CilOperands.FieldKey(operand);
        return fields.FirstOrDefault(field => field.Instance.Definition.Key == key);
    }

    private static bool Operates(CilInstruction instruction, CliTypeIdentity type) =>
        CilOperands.Type(instruction.Operand).Equals(type);


    // Whether the instruction reads a whole value of the type from memory, unprefixed: an ldobj or ldelem, which follows
    // the address or array it reads, an unbox.any, which reads the value out of its box (unbox T and ldobj T, not a
    // Nullable<T>'s, whose box holds a T), or an ldfld of a field of the type through an object or an address (not from
    // a struct value, whose field has no address), as a resumed suspension restores an awaited value task from its frame.
    private bool IsMemorySource(
        ImmutableArray<CilInstruction> instructions,
        int index,
        CliTypeIdentity type,
        ImmutableArray<CliValueKind> entryStack) =>
        (instructions[index].Operation is CilOperation.LoadObject or CilOperation.LoadArrayElement &&
                Operates(instructions[index], type) ||
            instructions[index].Operation == CilOperation.UnboxAny && Operates(instructions[index], type) &&
                _nullableTypes.Resolve(type) is null ||
            instructions[index] is { Operation: CilOperation.LoadField, Operand: CilOperand.FieldInstance { Value: var field } } &&
                !field.Definition.IsStatic && field.FieldType.Equals(type) &&
                entryStack.Length > 0 && IsAddressOrObject(entryStack[^1]) ||
            // A static field's value, read through the address ldsflda takes.
            instructions[index] is { Operation: CilOperation.LoadStaticField, Operand: CilOperand.FieldInstance { Value: var staticField } } &&
                staticField.FieldType.Equals(type)) &&
        // A volatile or unaligned prefix keeps the access whole; the method's first instruction has none.
        (index == 0 || instructions[index - 1].Operation is not (CilOperation.Volatile or CilOperation.Unaligned));

    // The candidates whose address, or the address of one of their fields, is still on the stack where control leaves a
    // block for another: a consumer past a branch target is one the walk back from it cannot find (Roslyn's `x?.M()` on a
    // nullable local dups the address, then reads HasValue, pops one copy on the null path and calls through the other on
    // the value path), so counting the consumers it does find cannot prove every copy reaches a planned access, unless
    // every consumer of the address on every path is known (accounted) and as many as its addresses.
    private static IEnumerable<int> AddressesLeavingBlocks(ControlFlowGraph graph, ImmutableArray<CilInstruction> instructions,
        StackDictionary entryStacks, StackSlotProducers producers,
        Dictionary<int, int> addresses, Dictionary<int, FieldAddress> fieldAddresses, Func<int, bool> accounted)
    {
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        foreach (var block in graph.Blocks)
        {
            var successors = graph.Successors[block.Index];
            if (successors.IsDefaultOrEmpty || !indices.TryGetValue(block.Terminator.Offset, out var last) ||
                !entryStacks.TryGetValue(block.Terminator.Offset, out var entry))
            {
                continue;
            }
            // The block is reached, so its successors are, each with its entry stack.
            var exitDepth = successors.Max(successor => entryStacks[graph.Blocks[successor].StartOffset].Length);
            if (exitDepth == 0) continue;
            // The slots below the operands the last instruction takes are the ones it leaves untouched; one it pushed
            // itself is its own. For a call, whose effect its method decides, every slot it could leave is searched,
            // which can only reject more.
            var effect = CilStackEffects.Of(instructions[last]);
            var untouched = effect is { } known ? entry.Length - known.Pops : Math.Min(entry.Length, exitDepth);
            for (var slot = 0; slot < exitDepth; slot++)
            {
                var producer = slot < untouched
                    ? producers.Find(last, slot, duplicates: true)
                    : effect is { Pushes: > 0 } ? last : null;
                if (producer is not { } at || !(addresses.ContainsKey(at) || fieldAddresses.ContainsKey(at)) || accounted(at)) continue;
                yield return addresses.TryGetValue(at, out var local) ? local : fieldAddresses[at].Local;
            }
        }
    }

    private static bool IsAddressOrObject(CliValueKind kind) =>
        kind is CliValueKind.ManagedReference or CliValueKind.ManagedAddress or CliValueKind.NativeInt;

    // Where a whole store of a value of the type puts it, when that is a field of the type (the field, through an
    // object or an address on the stack below the value) or the address an stobj of the type writes (no field).
    private static Destination? WholeDestination(CilInstruction consumer, CliTypeIdentity type) =>
        consumer switch
        {
            { Operation: CilOperation.StoreField, Operand: CilOperand.FieldInstance { Value: var field } }
                when !field.Definition.IsStatic && field.FieldType.Equals(type) => new(field),
            { Operation: CilOperation.StoreObject } when Operates(consumer, type) => new(null),
            _ => null,
        };

    private sealed record Destination(FieldInstanceModel? Field);

    // Whether an indirect load, store or initobj reads, writes or clears
    // exactly a field of the given type, as an access to its own local would.
    private static bool AccessesField(CilInstruction instruction, CliTypeIdentity field) =>
        instruction.Operation is CilOperation.LoadObject or CilOperation.StoreObject or CilOperation.InitializeObject &&
        CilOperands.Type(instruction.Operand) is var type &&
        field.StackKind switch
        {
            CliValueKind.ManagedReference => type.StackKind == CliValueKind.ManagedReference,
            // A vector field is read or written whole as any vector of its width.
            CliValueKind.V128 => type.StackKind == CliValueKind.V128 && SimdVectorStorage.Width(type) == SimdVectorStorage.Width(field),
            _ => PrimitiveStorageWidths.Of(type) is { } width && width == PrimitiveStorageWidths.Of(field),
        };

    // The lane of a System.Numerics vector field that an ldfld, stfld or ldflda through the field's address takes.
    private Field? VectorLane(CilInstruction instruction, CliTypeIdentity vector)
    {
        if (instruction.Operation is not (CilOperation.LoadField or CilOperation.StoreField or CilOperation.LoadFieldAddress) ||
            _lanes.Lane(instruction.Operand, vector) is null)
        {
            return null;
        }
        var definition = instruction.Operand is CilOperand.FieldInstance { Value: var field }
            ? field.Definition
            : _fields.GetField(CilOperands.FieldKey(instruction.Operand));
        return new(new(definition, vector, CliTypeIdentity.Primitive("f4", CliValueKind.F4)));
    }

    // What a store to the field does to its value beyond a store to a local of
    // the field's type: truncate it to the field's width. The typed stack holds
    // a value of the field's own kind; a native int a by-reference field takes,
    // as a span built over a pointer (ReadOnlySpan<T>(void*, int), which a UTF-8
    // literal's span is) stores it, is an address of the same width (ECMA-335
    // III.1.6) and stores as it is. An address a native int field takes keeps
    // the struct whole: null.
    private static ImmutableArray<CilInstruction>? StoreConversion(CliTypeIdentity field, CliValueKind value)
    {
        if (value == CliValueKind.NativeInt && field.StackKind == CliValueKind.ManagedAddress) return [];
        if (value != field.StackKind) return null;
        var narrowing = field.CanonicalName switch
        {
            "primitive:bool" or "primitive:u1" => (8, true),
            "primitive:i1" => (8, false),
            "primitive:char" or "primitive:u2" => (16, true),
            "primitive:i2" => (16, false),
            _ => ((int Bits, bool Unsigned)?)null,
        };
        return narrowing is { } width
            ? [Synthetic(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(width.Bits, width.Unsigned, false, false, false))]
            : [];
    }

    private static CilInstruction Synthetic(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    // A split local pushes each of its fields where it pushed the whole value,
    // so the stack can grow past the depth the body declared.

    private CilMethodBody Splice(
        CilMethodBody body,
        Dictionary<int, ImmutableArray<Field>> layouts,
        HashSet<int> split,
        Dictionary<int, Plan> plans,
        HashSet<int> callResultStores,
        HashSet<int> temporaries)
    {
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        var fieldLocals = new Dictionary<int, ImmutableArray<int>>();
        var shared = new Dictionary<int, int>();
        foreach (var local in split.Order())
        {
            fieldLocals[local] = [.. layouts[local].Select(field => Add(field.Type))];
        }
        int Add(CliTypeIdentity type)
        {
            locals.Add(type.StackKind);
            localTypes.Add(type);
            return localTypes.Count - 1;
        }
        // A whole value's temporary, which later rounds leave as it is.
        int Whole(int local)
        {
            var temporary = Add(body.LocalSignatureTypes[local]);
            temporaries.Add(temporary);
            return temporary;
        }
        int Temporary(int local) => shared.TryGetValue(local, out var temporary)
            ? temporary
            : shared[local] = Whole(local);

        var loadedFields = new Dictionary<int, ImmutableArray<(Field Field, int Local)>>();
        var replacements = new List<CilInstruction>[body.Instructions.Length];
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            var replacement = replacements[index] = [];
            if (!plans.TryGetValue(index, out var plan) || Effective(plan) is not { } effective)
            {
                replacement.Add(instruction);
                continue;
            }
            plan = effective;
            switch (plan)
            {
                case Removed:
                    replacement.Add(instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() });
                    break;
                case LoadField load:
                    replacement.Add(Local(CilOperation.LoadLocal, FieldLocal(load.Local, load.Field)));
                    break;
                case FieldAddress address:
                    replacement.Add(Local(CilOperation.LoadLocalAddress, FieldLocal(address.Local, address.Field)));
                    break;
                case StoreField store:
                    replacement.AddRange(store.Conversion);
                    replacement.Add(Local(CilOperation.StoreLocal, FieldLocal(store.Local, store.Field)));
                    break;
                case Clear clear:
                    foreach (var (field, local) in Pairs(clear.Local))
                    {
                        // A struct field's local is cleared in place, as the struct was.
                        if (field.Type.StackKind == CliValueKind.ValueType)
                        {
                            replacement.Add(Local(CilOperation.LoadLocalAddress, local));
                            replacement.Add(Synthetic(CilOperation.InitializeObject, new CilOperand.TypeIdentity(field.Type)));
                            continue;
                        }
                        replacement.AddRange(Zero(field.Type));
                        replacement.Add(Local(CilOperation.StoreLocal, local));
                    }
                    break;
                case CopySource:
                case JoinStore:
                    replacement.Add(instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() });
                    break;
                // A copy field by field: at a copy's store, or where a join's path loaded its value.
                case FieldCopy copy:
                    foreach (var (from, to) in fieldLocals[copy.From].Zip(fieldLocals[copy.To]))
                    {
                        replacement.Add(Local(CilOperation.LoadLocal, from));
                        replacement.Add(Local(CilOperation.StoreLocal, to));
                    }
                    break;
                case LoadWhole load:
                    {
                        var argument = ArgumentOfCall(body.Instructions, index, body.LocalSignatureTypes[load.Local]);
                        // A call's argument gets a temporary of its own, built here and read only by the call.
                        var temporary = argument ? Whole(load.Local) : Temporary(load.Local);
                        if (argument || index + 1 < body.Instructions.Length && body.Instructions[index + 1].Operation == CilOperation.Return)
                        {
                            replacement.Add(Local(CilOperation.LoadLocalAddress, temporary));
                            replacement.Add(Synthetic(CilOperation.InitializeObject, new CilOperand.TypeIdentity(body.LocalSignatureTypes[load.Local])));
                        }
                        foreach (var (field, local) in Pairs(load.Local))
                        {
                            replacement.Add(Local(CilOperation.LoadLocalAddress, temporary));
                            replacement.Add(Local(CilOperation.LoadLocal, local));
                            replacement.Add(Synthetic(CilOperation.StoreField, new CilOperand.FieldInstance(field.Instance)));
                        }
                        replacement.Add(Local(CilOperation.LoadLocal, temporary));
                        break;
                    }
                case SourceAddress:
                    // The element's address replaces its value: ldelema, the
                    // field's ldflda, the box's unbox, or the address ldobj
                    // would have read.
                    replacement.Add(instruction.Operation switch
                    {
                        CilOperation.LoadArrayElement => instruction with { Operation = CilOperation.LoadArrayElementAddress },
                        CilOperation.UnboxAny => instruction with { Operation = CilOperation.Unbox },
                        CilOperation.LoadField => instruction with { Operation = CilOperation.LoadFieldAddress },
                        CilOperation.LoadStaticField => instruction with { Operation = CilOperation.LoadStaticFieldAddress },
                        _ => instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() },
                    });
                    break;
                case LoadInto:
                    replacement.Add(instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() });
                    break;
                case StoreInto store:
                    {
                        // The destination's address, then each field stored through it.
                        if (store.Field is { } destination)
                        {
                            replacement.Add(Synthetic(CilOperation.LoadFieldAddress, new CilOperand.FieldInstance(destination)));
                        }
                        var pairs = Pairs(store.Local).ToArray();
                        for (var field = 0; field < pairs.Length; field++)
                        {
                            if (field < pairs.Length - 1)
                            {
                                replacement.Add(Synthetic(CilOperation.Duplicate, new CilOperand.None()));
                            }
                            replacement.Add(Local(CilOperation.LoadLocal, pairs[field].Local));
                            replacement.Add(Synthetic(CilOperation.StoreField, new CilOperand.FieldInstance(pairs[field].Field.Instance)));
                        }
                        break;
                    }
                case StoreFromSource store:
                    {
                        var loaded = Loaded(store.Local);
                        for (var field = 0; field < loaded.Length; field++)
                        {
                            if (field < loaded.Length - 1)
                            {
                                replacement.Add(Synthetic(CilOperation.Duplicate, new CilOperand.None()));
                            }
                            replacement.Add(Synthetic(CilOperation.LoadField, new CilOperand.FieldInstance(loaded[field].Field.Instance)));
                            replacement.Add(Local(CilOperation.StoreLocal, loaded[field].Local));
                        }
                        break;
                    }
                case StoreWhole store:
                    {
                        // A call's result gets a temporary of its own, read only here.
                        var temporary = callResultStores.Contains(index) ? Whole(store.Local) : Temporary(store.Local);
                        replacement.Add(Local(CilOperation.StoreLocal, temporary));
                        foreach (var (field, local) in Pairs(store.Local))
                        {
                            replacement.Add(Local(CilOperation.LoadLocalAddress, temporary));
                            replacement.Add(Synthetic(CilOperation.LoadField, new CilOperand.FieldInstance(field.Instance)));
                            replacement.Add(Local(CilOperation.StoreLocal, local));
                        }
                        break;
                    }
            }
        }

        var starts = new Dictionary<int, int>();
        var count = 0;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            starts.Add(body.Instructions[index].Offset, count);
            count += replacements[index].Count;
        }
        starts.Add(body.Instructions[^1].NextOffset, count);
        var rewritten = ImmutableArray.CreateBuilder<CilInstruction>(count);
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var source = body.Instructions[index].SourceOffset;
            foreach (var instruction in replacements[index])
            {
                rewritten.Add(new CilInstruction(rewritten.Count, rewritten.Count + 1, instruction.Operation,
                    RenumberedInstructions.Operand(instruction.Operand, starts))
                {
                    OriginalOffset = source,
                    SequencePointOffset = instruction.SequencePointOffset ?? body.Instructions[index].SequencePointOffset,
                    CallSite = instruction.CallSite,
                    InlinedFrom = instruction.InlinedFrom,
                    Suspends = instruction.Suspends,
                });
            }
        }
        return body with
        {
            Instructions = rewritten.MoveToImmutable(),
            Locals = locals.ToImmutable(),
            LocalSignatureTypes = localTypes.ToImmutable(),
            ExceptionRegions = [.. body.ExceptionRegions.Select(region => RenumberedInstructions.Region(region, starts))],
        };

        // What a plan does once the split locals are known, or null to keep
        // the instruction. A copy is field by field only when both sides are
        // split; otherwise each side is the whole load or store of its own local.
        Plan? Effective(Plan plan) => plan switch
        {
            CopySource copy when split.Contains(copy.To) && split.Contains(copy.From) => copy,
            CopySource copy => split.Contains(copy.From) ? new LoadWhole(copy.From) : null,
            CopyTarget copy when split.Contains(copy.To) && split.Contains(copy.From) => copy,
            CopyTarget copy => split.Contains(copy.To) ? new StoreWhole(copy.To) : null,
            JoinCopy copy when split.Contains(copy.To) => copy,
            JoinCopy copy => split.Contains(copy.From) ? new LoadWhole(copy.From) : null,
            _ => split.Contains(plan.Local) ? plan : null,
        };
        int FieldLocal(int local, Field field) => fieldLocals[local][layouts[local].IndexOf(field)];
        // The fields a whole store from memory loads: those the local's reads
        // need, every field where its whole value is read, and at least one so
        // the source's null check stays.
        ImmutableArray<(Field Field, int Local)> Loaded(int local) =>
            loadedFields.TryGetValue(local, out var cached) ? cached : loadedFields[local] = LoadedFields(local);
        ImmutableArray<(Field Field, int Local)> LoadedFields(int local)
        {
            var effective = plans.Values.Select(Effective).OfType<Plan>().ToArray();
            if (effective.Any(plan => plan is LoadWhole { Local: var whole } && whole == local ||
                    plan is LoadInto { Local: var into } && into == local ||
                    plan is CopySource { From: var from } && from == local ||
                    plan is JoinCopy { From: var joined } && joined == local))
            {
                return [.. Pairs(local)];
            }
            var read = effective
                .Select(plan => plan switch
                {
                    LoadField load when load.Local == local => load.Field,
                    FieldAddress address when address.Local == local => address.Field,
                    _ => null,
                })
                .OfType<Field>()
                .ToHashSet();
            var pairs = Pairs(local).Where(pair => read.Contains(pair.Field)).ToImmutableArray();
            return pairs.IsEmpty ? [Pairs(local).First()] : pairs;
        }
        IEnumerable<(Field Field, int Local)> Pairs(int local) => layouts[local].Zip(fieldLocals[local]);
    }

    private static CilInstruction Local(CilOperation operation, int local) =>
        Synthetic(operation, new CilOperand.Index(local));

    private static ImmutableArray<CilInstruction> Zero(CliTypeIdentity type) => type.StackKind switch
    {
        CliValueKind.I8 => [Synthetic(CilOperation.LoadInt64, new CilOperand.ConstantI8(0))],
        CliValueKind.F4 => [Synthetic(CilOperation.LoadFloat32, new CilOperand.ConstantF4(0))],
        CliValueKind.F8 => [Synthetic(CilOperation.LoadFloat64, new CilOperand.ConstantF8(0))],
        // A null byref is the address zero, as for a native int.
        CliValueKind.NativeInt or CliValueKind.ManagedAddress =>
        [
            Synthetic(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Synthetic(CilOperation.ConvertNativeInt, new CilOperand.None()),
        ],
        CliValueKind.ManagedReference => [Synthetic(CilOperation.LoadNull, new CilOperand.None())],
        CliValueKind.V128 => [Synthetic(CilOperation.DefaultValue, new CilOperand.TypeIdentity(type))],
        _ => [Synthetic(CilOperation.LoadInt32, new CilOperand.ConstantI4(0))],
    };

    private abstract record Plan(int Local);

    private sealed record Removed(int Local) : Plan(Local);

    private sealed record LoadField(int Local, Field Field) : Plan(Local);

    // The field's address becomes the address of its local.
    private sealed record FieldAddress(int Local, Field Field) : Plan(Local);

    private sealed record StoreField(int Local, Field Field, ImmutableArray<CilInstruction> Conversion) : Plan(Local);

    private sealed record Clear(int Local) : Plan(Local);

    private sealed record LoadWhole(int Local) : Plan(Local);

    private sealed record StoreWhole(int Local) : Plan(Local);

    // The ldobj or ldelem whose value a whole store takes, which now leaves
    // the value's address for the store to read fields from.
    private sealed record SourceAddress(int Local) : Plan(Local);

    private sealed record StoreFromSource(int Local) : Plan(Local);

    // A whole load that a store of its own type takes, which now pushes nothing.
    private sealed record LoadInto(int Local) : Plan(Local);

    // That store: each field into the destination field's address (or the stobj's address when Field is null).
    private sealed record StoreInto(int Local, FieldInstanceModel? Field) : Plan(Local);

    private sealed record CopySource(int From, int To) : Plan(From);

    // A plan that copies From's fields into To's where it stands.
    private abstract record FieldCopy(int From, int To, int Local) : Plan(Local);

    private sealed record CopyTarget(int From, int To) : FieldCopy(From, To, To);

    // A whole load of From whose value reaches To's store only through a join.
    private sealed record JoinCopy(int From, int To) : FieldCopy(From, To, From);

    // The join's store into To, which the copies on its paths have made.
    private sealed record JoinStore(int To) : Plan(To);
}
