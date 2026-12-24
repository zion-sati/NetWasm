// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// A body as the struct view uses are read in it: its code, the stack each reachable instruction starts with, and the
// instruction that pushed each value.
internal sealed record StructViewBody(CilMethodBody Code, ValidatedControlFlowGraph Validated, StackValueOrigins Origins);

internal interface IStructViewUseReader
{
    // Whether the use of the local at the index is one retyping the local changes as it should, recorded in uses;
    // otherwise the local keeps its type.
    bool Read(StructViewBody body, int index, int local, StructViewLocalUses uses);
}

// One use of a struct local of type A, followed across joins (StackValueOrigins), is one a retype to a struct B changes
// as it should when it is:
// - its address, taken only by Unsafe.As<A, B>, directly or through Unsafe.AsRef<A>(in A), which return the address
//   they take: both go (Dropped), and B is a target;
// - its address, taken only by initobj A, which clears the same bytes as initobj B (Clears);
// - a store of a value only that store takes, loaded by ldobj A from Unsafe.As<B, A> of an address only that view
//   takes (Loads): B is a target, and where that address is ldloca of a B local, the load is that local's value;
// - a store of another local's value, or a load only a store into another local takes (Copies).
internal sealed class StructViewUseReader(IRuntimeIntrinsicRegistry intrinsics) : IStructViewUseReader
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));

    public bool Read(StructViewBody body, int index, int local, StructViewLocalUses uses)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(uses);
        var instructions = body.Code.Instructions;
        var type = body.Code.LocalSignatureTypes[local];
        switch (instructions[index].Operation)
        {
            case CilOperation.LoadLocalAddress:
                return Address(body, index, type, uses);
            case CilOperation.StoreLocal:
                return Stored(body, index, type, uses);
            default:
                if (Consumer(body, index) is not { } store || instructions[store].Operation != CilOperation.StoreLocal ||
                    Producer(body, store) != index)
                {
                    return false;
                }
                uses.Copies.Add(((CilOperand.Index)instructions[store].Operand).Value);
                return true;
        }
    }

    private bool Address(StructViewBody body, int index, CliTypeIdentity type, StructViewLocalUses uses)
    {
        var instructions = body.Code.Instructions;
        if (Consumer(body, index) is not { } consumer || Producer(body, consumer) != index) return false;
        if (instructions[consumer] is { Operation: CilOperation.InitializeObject, Operand: CilOperand.TypeIdentity { Value: var cleared } })
        {
            if (!cleared.Equals(type)) return false;
            uses.Clears.Add(consumer);
            return true;
        }
        var (asRef, view) = ((int?)null, consumer);
        if (Method(body, consumer, RuntimeIntrinsic.UnsafeAsRefManaged) is [var referenced])
        {
            if (!referenced.Equals(type) || Consumer(body, consumer) is not { } next || Producer(body, next) != consumer)
                return false;
            (asRef, view) = (consumer, next);
        }
        if (Method(body, view, RuntimeIntrinsic.UnsafeAs) is not [var from, var to] || !from.Equals(type)) return false;
        if (asRef is { } call) uses.Dropped.Add(call);
        uses.Dropped.Add(view);
        uses.Targets.Add(to);
        return true;
    }

    private bool Stored(StructViewBody body, int index, CliTypeIdentity type, StructViewLocalUses uses)
    {
        var instructions = body.Code.Instructions;
        if (Producer(body, index) is not { } value) return false;
        if (instructions[value] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var copied } })
        {
            uses.Copies.Add(copied);
            return true;
        }
        if (instructions[value] is not { Operation: CilOperation.LoadObject, Operand: CilOperand.TypeIdentity { Value: var loaded } } ||
            !loaded.Equals(type) || Prefixed(body, value) || Producer(body, value) is not { } view ||
            Method(body, view, RuntimeIntrinsic.UnsafeAs) is not [var from, var to] || !to.Equals(type))
        {
            return false;
        }
        uses.Targets.Add(from);
        var address = Producer(body, view) is { } producer &&
            instructions[producer] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } &&
            body.Code.LocalSignatureTypes[local].Equals(from)
                ? producer
                : (int?)null;
        uses.Loads.Add(new StructViewLoad(address, view, value));
        return true;
    }

    // The type arguments of a call to the intrinsic, or none.
    private ImmutableArray<CliTypeIdentity> Method(StructViewBody body, int index, RuntimeIntrinsic intrinsic) =>
        body.Code.Instructions[index] is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } &&
        _intrinsics.TryGetIntrinsic(method.Definition.Key, out var found) && found == intrinsic
            ? method.MethodArguments
            : [];

    // A load a volatile. or unaligned. prefix keeps as it is. A load takes an address, so some instruction is before it.
    private static bool Prefixed(StructViewBody body, int index) =>
        body.Code.Instructions[index - 1].Operation is CilOperation.Volatile or CilOperation.Unaligned;

    // The instruction that pushed the value on top of the stack the instruction starts with, where it alone takes it;
    // none for an instruction no path reaches. Every instruction asked takes a value, so its stack is not empty.
    private static int? Producer(StructViewBody body, int consumer) =>
        body.Validated.InstructionEntryStacks.TryGetValue(body.Code.Instructions[consumer].Offset, out var stack)
            ? body.Origins.SoleProducer(consumer, stack.Length - 1)
            : null;

    // The one instruction that takes the value the producer pushes.
    private static int? Consumer(StructViewBody body, int producer) =>
        body.Origins.ConsumersOf(producer) is { Count: 1 } consumers ? consumers.Single() : null;
}
