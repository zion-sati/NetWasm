// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface IByReferenceLocalForwarder
{
    // The body with each by-reference local that holds a System.Numerics vector variable's address, or the address of
    // another variable `others` accepts, replaced by that address.
    ByReferenceForwarding Rewrite(CilMethodBody body, Func<AddressedVariable, bool> others);
}

// A by-reference local that holds a variable's address, as `ref var r = ref v` and an inlined call's spill of a
// receiver or a ref argument leave it, is that address: each load of it becomes the variable's ldloca or ldarga, and
// the store goes. The address of a variable never changes, so the loads read what they read before; the variable's
// accesses through it can then become accesses to its value. The local is stored once and loaded only after it; a
// pinned or addressed local keeps its storage. The store takes an address pushed in its block, also under values the
// block pushes after it, as an inlined call's spill of its arguments stores them last first, or pushed before a join
// every path into the store passes, where the store alone takes it (StackValueOrigins), as a conditional argument
// leaves an inlined call's earlier by-reference argument. A System.Numerics vector's holder always goes, as its lane stores need its address; another variable's
// goes when the caller accepts the variable, as one that stays in memory would compute its address at every use
// instead of loading it once. A local that holds a vector's lane address, `ldloca v; ldflda X` in the store's block,
// as `ref var x = ref v.X`, a switch expression's compound assignment and a deconstruction's earlier targets leave it,
// goes the same way: the address of v.X never changes, so each load becomes those two instructions again and the lane
// rewrites see v's own lane accesses.
internal sealed class ByReferenceLocalForwarder(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IJoinedLocalAddressesFactory joinedAddresses,
    bool enabled) : IByReferenceLocalForwarder
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IJoinedLocalAddressesFactory _joinedAddresses = joinedAddresses ??
        throw new ArgumentNullException(nameof(joinedAddresses));

    public ByReferenceForwarding Rewrite(CilMethodBody body, Func<AddressedVariable, bool> others)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(others);
        var forwardedOthers = ImmutableHashSet.CreateBuilder<AddressedVariable>();
        if (!enabled) return new(body, forwardedOthers.ToImmutable());
        var instructions = body.Instructions;
        var candidates = new Dictionary<int, (List<int> Stores, List<int> Loads, bool Addressed)>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is not
                {
                    Operation: CilOperation.StoreLocal or CilOperation.LoadLocal or CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local },
                } instruction ||
                (uint)local >= (uint)body.LocalSignatureTypes.Length ||
                body.LocalSignatureTypes[local].Shape != CliTypeShape.ManagedByReference ||
                body.PinnedLocals.Contains(local))
            {
                continue;
            }
            if (!candidates.TryGetValue(local, out var uses))
            {
                uses = ([], [], false);
            }
            if (instruction.Operation == CilOperation.StoreLocal) uses.Stores.Add(index);
            else if (instruction.Operation == CilOperation.LoadLocal) uses.Loads.Add(index);
            else uses.Addressed = true;
            candidates[local] = uses;
        }
        // A local can hold a variable's address only where the body takes one.
        if (candidates.Count == 0 || !instructions.Any(static instruction =>
                instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress))
        {
            return new(body, forwardedOthers.ToImmutable());
        }
        // The body's stacks, built once a local qualifies.
        ImmutableDictionary<int, ImmutableArray<CliValueKind>>? entryStacks = null;
        StackSlotProducers? producers = null;
        IJoinedLocalAddresses? joined = null;
        var rewritten = instructions.ToBuilder();
        var changed = false;
        // Each load of a lane's holder, which becomes two instructions.
        var laneLoads = new List<BranchShapes.Span>();
        foreach (var (_, (stores, loads, addressed)) in candidates)
        {
            if (addressed || stores.Count != 1) continue;
            var store = stores[0];
            if (loads.Any(load => load < store)) continue;
            entryStacks ??= _stacks.Validate(_graphs.Build(body)).InstructionEntryStacks;
            producers ??= new StackSlotProducers(body, entryStacks);
            joined ??= _joinedAddresses.Create(body, entryStacks);
            var top = entryStacks.TryGetValue(instructions[store].Offset, out var stack) ? stack.Length - 1 : -1;
            if ((producers.FindTop(store) ?? joined.Producer(store, top)) is not { } producer) continue;
            if (VectorOfLane(body, producers, producer) is { } vector)
            {
                rewritten[vector] = Removed(instructions[vector]);
                rewritten[producer] = Removed(instructions[producer]);
                rewritten[store] = Removed(instructions[store]);
                foreach (var load in loads)
                {
                    laneLoads.Add(new(load, load,
                    [
                        BranchShapes.Synthetic(instructions[load], instructions[vector].Operation, instructions[vector].Operand),
                        BranchShapes.Synthetic(instructions[load], CilOperation.LoadFieldAddress, instructions[producer].Operand),
                    ]));
                }
                changed = true;
                continue;
            }
            if (instructions[producer] is not
                { Operation: CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress } address)
            {
                continue;
            }
            if (!IsVector(body, address))
            {
                var variable = new AddressedVariable(
                    address.Operation == CilOperation.LoadArgumentAddress, ((CilOperand.Index)address.Operand).Value);
                if (!others(variable)) continue;
                forwardedOthers.Add(variable);
            }
            rewritten[producer] = Removed(address);
            rewritten[store] = Removed(instructions[store]);
            foreach (var load in loads)
            {
                rewritten[load] = instructions[load] with { Operation = address.Operation, Operand = address.Operand };
            }
            changed = true;
        }
        if (!changed) return new(body, forwardedOthers.ToImmutable());
        var forwarded = body with { Instructions = rewritten.ToImmutable() };
        if (laneLoads.Count > 0)
        {
            laneLoads.Sort(static (left, right) => left.First.CompareTo(right.First));
            forwarded = BranchShapes.Splice(forwarded, laneLoads);
        }
        return new(forwarded, forwardedOthers.ToImmutable());
    }

    private static CilInstruction Removed(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };

    // The ldloca or ldarga of the System.Numerics vector whose lane's address the instruction takes, `ldloca v;
    // ldflda X` in one block; none for any other instruction.
    private static int? VectorOfLane(CilMethodBody body, StackSlotProducers producers, int instruction) =>
        body.Instructions[instruction].Operation == CilOperation.LoadFieldAddress &&
        producers.FindTop(instruction) is { } address && IsVector(body, body.Instructions[address])
            ? address
            : null;

    // Whether the instruction is the ldloca or ldarga of a System.Numerics vector local or argument.
    private static bool IsVector(CilMethodBody body, CilInstruction address) => address switch
    {
        // A local a rewrite added without its signature type is not known to be one.
        { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } =>
            (uint)local < (uint)body.LocalSignatureTypes.Length &&
            VectorLaneFields.Lanes(body.LocalSignatureTypes[local]) is not null,
        { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var argument } } =>
            IsVectorParameter(body, body.Method.IsStatic ? argument : argument - 1),
        _ => false,
    };

    private static bool IsVectorParameter(CilMethodBody body, int parameter)
    {
        var parameters = (body.MethodInstance?.Signature ?? body.Method.Signature).ParameterSignatureTypes;
        return (uint)parameter < (uint)parameters.Length && VectorLaneFields.Lanes(parameters[parameter]) is not null;
    }
}
