// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IQuietLoopProver
{
    // Whether no instruction from head up to (not including) back can start a collection, except on its way to a
    // throw: a reference a rewrite keeps across the loop then needs no root.
    bool Proves(ImmutableArray<CilInstruction> instructions, int head, int back);
}

// A loop that calls nothing but Unsafe and Vector128 intrinsics, which compute addresses, indexes, sizes and vector
// values, and allocates nothing.
internal sealed class QuietLoopProver(IRuntimeIntrinsicRegistry intrinsics) : IQuietLoopProver
{
    // Intrinsics that compute addresses, indexes and sizes, or Vector128 values, and allocate nothing.
    private static readonly ImmutableHashSet<RuntimeIntrinsic> AddressIntrinsics =
    [
        RuntimeIntrinsic.UnsafeAdd, RuntimeIntrinsic.UnsafeAs, RuntimeIntrinsic.UnsafeAsRef,
        RuntimeIntrinsic.UnsafeAsRefManaged, RuntimeIntrinsic.UnsafeNullRef, RuntimeIntrinsic.UnsafeIsAddressGreaterThan,
        RuntimeIntrinsic.UnsafeSizeOf, RuntimeIntrinsic.UnsafeByteOffset, RuntimeIntrinsic.UnsafeAddByteOffset,
        RuntimeIntrinsic.NonZeroAddress, RuntimeIntrinsic.InBoundsIndex,
    ];

    // Instructions that call code or allocate, either of which may collect.
    private static readonly ImmutableHashSet<CilOperation> Collecting =
    [
        CilOperation.Call, CilOperation.CallVirtual, CilOperation.CallIndirect, CilOperation.NewObject, CilOperation.Box,
        CilOperation.NewArray, CilOperation.NewRectangularArray, CilOperation.NewBoundedRectangularArray,
        CilOperation.LoadString, CilOperation.MaterializeType, CilOperation.MaterializeMethod, CilOperation.MaterializeField,
        CilOperation.GetObjectType, CilOperation.LoadFunction, CilOperation.LoadVirtualFunction,
    ];

    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public bool Proves(ImmutableArray<CilInstruction> instructions, int head, int back)
    {
        for (var index = head; index < back; index++)
        {
            var instruction = instructions[index];
            if (Collecting.Contains(instruction.Operation) &&
                !(Intrinsic(instruction) is { } intrinsic &&
                    (AddressIntrinsics.Contains(intrinsic) || RuntimeIntrinsicKinds.IsSimdVector(intrinsic))) &&
                !Throws(instructions, index + 1, back))
            {
                return false;
            }
        }
        return true;
    }

    // A throw follows, after a null at most.
    private static bool Throws(ImmutableArray<CilInstruction> instructions, int index, int back)
    {
        if (index < back && instructions[index].Operation == CilOperation.LoadNull) index++;
        return index < back && instructions[index].Operation == CilOperation.Throw;
    }

    private RuntimeIntrinsic? Intrinsic(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance } &&
        _intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic)
            ? intrinsic
            : null;
}
