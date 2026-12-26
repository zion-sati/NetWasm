// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission;

internal interface IDirectValueLoadSelector
{
    ImmutableHashSet<int> Select(StructuredMethod method);
}

// Without the struct classifier and call classifier no argument goes by its fields, so nothing in memory is read in place
// for a call.
internal sealed class DirectValueLoadSelector(
    IFrameAddressTracer addresses,
    IPendingWriteFinder writes,
    IStructResultClassifier? classifier = null,
    IStructConventionCallClassifier? calls = null) : IDirectValueLoadSelector
{
    private readonly IFrameAddressTracer _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IPendingWriteFinder _writes = writes ?? throw new ArgumentNullException(nameof(writes));

    public ImmutableHashSet<int> Select(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var instructions = method.Header.Instructions
            .Where(instruction =>
                method.InstructionEntryStacks.ContainsKey(instruction.Offset))
            .ToArray();
        var selected = ImmutableHashSet.CreateBuilder<int>();
        for (var index = 0; index + 1 < instructions.Length; index++)
        {
            var load = instructions[index];
            if (load.Operation is not (CilOperation.LoadArgument or
                    CilOperation.LoadLocal or CilOperation.LoadArrayElement or
                    CilOperation.LoadRectangularArrayElement or CilOperation.LoadObject or
                    CilOperation.LoadStaticField) &&
                !(load.Operation == CilOperation.LoadField && ReadsMemory(method.InstructionEntryStacks[load.Offset])))
            {
                continue;
            }
            // Nops between the load and its consumer run nothing (a pass that removes instructions leaves nops in their
            // place, to keep offsets). Only a load scans, and a nop is not a load, so each nop is walked once.
            var after = index + 1;
            var reached = load.NextOffset;
            while (after + 1 < instructions.Length && instructions[after].Offset == reached &&
                   instructions[after].Operation == CilOperation.Nop)
            {
                reached = instructions[after++].NextOffset;
            }
            var next = instructions[after];
            if (reached == next.Offset &&
                next.Operation is (CilOperation.Return or
                    CilOperation.StoreLocal or CilOperation.StoreArgument))
            {
                // These adjacent consumers finish the by-value transfer before
                // another instruction can observe or mutate the source. Keep
                // the consumer's copy; the load needs no separate snapshot.
                selected.Add(load.Offset);
            }
        }
        // A filter runs in the first pass while the call that threw is still active, so one that writes a local or
        // argument a callee reads in place would show the callee's finally handlers the change, where the callee's own
        // copy would not; a catch, finally or fault handler runs only once the callee has left.
        if (!method.ExceptionGroups.Values.Any(group => group.Clauses.Any(clause => clause.FilterOffset is not null)))
        {
            SelectStackTransfers(method, selected);
        }
        return selected.ToImmutable();
    }

    private void SelectStackTransfers(
        StructuredMethod method,
        ImmutableHashSet<int>.Builder selected)
    {
        // A local or argument no address of which escapes changes only by its
        // own stores and the writes through its own address, so a call can read
        // it in place: the callee owns no copy it does not make, and one that
        // writes its parameter copies it first. One whose address escapes may
        // change at any call and any write through an address the walk cannot
        // name, through an address taken before its value was read, so those drop
        // that value; a write through the slot's own address drops it too.
        // An array element, a static field, an object's field or a value read
        // through a reference changes only through memory, or, for the last,
        // by a store to a slot whose address escapes. So a call that takes it
        // by its fields reads them in place, at the call, when nothing between
        // its load and the call writes there, calls or collects: the fields
        // are what the load would have copied, and no address into memory
        // outlives the call's own reads.
        var (escaping, accesses) = _addresses.Trace(method);

        foreach (var block in method.Blocks.Values)
        {
            var origins = new List<CilInstruction?>();
            int? nextOffset = null;
            foreach (var instruction in block.Instructions)
            {
                if (!method.InstructionEntryStacks.TryGetValue(instruction.Offset, out var entry))
                {
                    origins.Clear();
                    nextOffset = null;
                    continue;
                }
                if (nextOffset != instruction.Offset || origins.Count != entry.Length)
                {
                    origins.Clear();
                    origins.AddRange(Enumerable.Repeat<CilInstruction?>(null, entry.Length));
                }
                nextOffset = instruction.NextOffset;

                switch (instruction.Operation)
                {
                    case CilOperation.LoadLocal:
                    case CilOperation.LoadArgument:
                        origins.Add(instruction);
                        break;
                    case CilOperation.LoadObject when origins.Count > 0:
                        // Through a slot's own address it is that slot's value, whose own stores would change it.
                        origins[^1] = accesses.ContainsKey(instruction.Offset) ? null : InMemory(instruction);
                        break;
                    case CilOperation.StoreField or CilOperation.StoreObject when origins.Count >= 2:
                        origins.RemoveRange(origins.Count - 2, 2);
                        Drop(origins, _writes.Find(escaping, accesses.GetValueOrDefault(instruction.Offset), origins));
                        break;
                    case CilOperation.InitializeObject when origins.Count > 0:
                        origins.RemoveAt(origins.Count - 1);
                        Drop(origins, _writes.Find(escaping, accesses.GetValueOrDefault(instruction.Offset), origins));
                        break;
                    case CilOperation.LoadLocalAddress:
                    case CilOperation.LoadArgumentAddress:
                    case CilOperation.LoadInt32:
                    case CilOperation.LoadInt64:
                    case CilOperation.LoadFloat32:
                    case CilOperation.LoadFloat64:
                    case CilOperation.LoadVector128:
                    case CilOperation.LoadNull:
                        origins.Add(null);
                        break;
                    case CilOperation.Nop:
                        break;
                    case CilOperation.StoreLocal:
                    case CilOperation.StoreArgument:
                        if (origins.Count > 0)
                        {
                            if (origins[^1] is { } origin)
                            {
                                selected.Add(origin.Offset);
                            }
                            origins.RemoveAt(origins.Count - 1);
                        }
                        Drop(origins, _writes.Find(escaping, instruction, origins));
                        break;
                    case CilOperation.LoadArrayElement:
                        ConsumeArrayInputs(origins, 2, InMemory(instruction));
                        break;
                    case CilOperation.LoadArrayElementReference:
                        ConsumeArrayInputs(origins, 2, null);
                        break;
                    case CilOperation.LoadRectangularArrayElement:
                        var array = ((CilOperand.TypeIdentity)instruction.Operand).Value;
                        ConsumeArrayInputs(origins, array.ArrayRank + 1, null);
                        break;
                    case CilOperation.LoadField when origins.Count > 0:
                        // A read writes nothing and runs no code; it may throw, which leaves every pending value unread.
                        origins[^1] = !accesses.ContainsKey(instruction.Offset) && ReadsMemory(entry)
                            ? InMemory(instruction)
                            : null;
                        break;
                    case CilOperation.LoadFieldAddress or CilOperation.LoadArrayLength when origins.Count > 0:
                        origins[^1] = null;
                        break;
                    case CilOperation.LoadStaticField:
                        // It may run the type's static constructor first.
                        Drop(origins, _writes.Find(escaping, null, origins));
                        origins.Add(InMemory(instruction));
                        break;
                    case CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject
                        when instruction.Operand is CilOperand.MethodInstance { Value: var called }:
                        var consumed = called.CallStackEffect(instruction.Operation).Pops;
                        if (origins.Count < consumed)
                        {
                            origins.Clear();
                            break;
                        }
                        // The receiver is an address or an object; the arguments
                        // after it are passed by value.
                        var first = origins.Count - called.Signature.ParameterTypes.Length;
                        for (var argument = first; argument < origins.Count; argument++)
                        {
                            if (origins[argument] is not { } origin)
                            {
                                continue;
                            }
                            if (origin.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument
                                ? !escaping.Contains(origin)
                                : TakesFields(instruction.Operation, called, argument - first))
                            {
                                selected.Add(origin.Offset);
                            }
                        }
                        origins.RemoveRange(origins.Count - consumed, consumed);
                        // The call may write anything in memory still waiting beneath its arguments, and any local or
                        // argument an address of which escapes.
                        Drop(origins, _writes.Find(escaping, null, origins));
                        if (instruction.Operation == CilOperation.NewObject ||
                            called.Signature.ReturnType != CliValueKind.Void)
                        {
                            origins.Add(null);
                        }
                        break;
                    default:
                        // Calls, indirect writes, escaping addresses and unknown
                        // evaluations require a snapshot. No origin crosses a
                        // block boundary or an explicit exception region.
                        origins.Clear();
                        break;
                }
            }
        }
    }

    // The load of a whole value in memory, which a call taking it by its fields (so a struct) may read in place.
    private CilInstruction? InMemory(CilInstruction load) =>
        classifier is not null && calls is not null ? load : null;

    // Whether a field load with this entry stack reads through an object or a reference. The field of a value on the stack
    // lies in that value's temporary, or in its vector.
    private static bool ReadsMemory(ImmutableArray<CliValueKind> entry) =>
        entry is [.., CliValueKind.ManagedReference or CliValueKind.ManagedAddress or CliValueKind.NativeInt];

    // Whether the call passes the argument filling the parameter at the index by its fields, read at the call: a
    // managed body's convention, or a virtual call's, whose targets all take it so.
    private bool TakesFields(CilOperation operation, MethodInstanceModel called, int parameter) =>
        operation is CilOperation.Call or CilOperation.CallVirtual &&
        (calls!.CallsBody(called) || operation == CilOperation.CallVirtual && called.Definition.IsVirtual) &&
        StructParameters.Shape(classifier, called.Signature.ParameterSignatureTypes[parameter]) is not null;

    // Forgets each waiting value a write may change: it is read before the write, into its copy.
    private static void Drop(List<CilInstruction?> origins, ImmutableArray<int> changed)
    {
        foreach (var position in changed)
        {
            origins[position] = null;
        }
    }

    private static void ConsumeArrayInputs(List<CilInstruction?> origins, int count, CilInstruction? element)
    {
        // Array reads cannot mutate a suspended local/argument value. Their
        // existing null/bounds checks either return a value or unwind; the
        // consumer still owns its copy before any later call can mutate it.
        if (origins.Count < count)
        {
            origins.Clear();
            return;
        }
        origins.RemoveRange(origins.Count - count, count);
        origins.Add(element);
    }
}
