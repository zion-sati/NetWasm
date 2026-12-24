// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

// The address of a local, argument, static, array element (of any rank: the
// element address checks its array and indices) or field, or of the value a box holds, is never null; Unsafe's
// retyping keeps its address's; an array's data reference is never null,
// the call having checked the array, nor is an address NonZeroAddress marks, which loop versioning's test covered.
// Offsetting does not keep it: an access throws where the address it computes is 0, which an offset from a non-null
// address can reach, unless the address is in a static's initial data and the offset stays in what is left of it.
internal sealed class AddressOriginReader(IStaticDataRoomReader rooms, IIntrinsicCallReader intrinsicCalls) : IAddressOriginReader
{
    private readonly IStaticDataRoomReader _rooms = rooms ?? throw new ArgumentNullException(nameof(rooms));
    private readonly IIntrinsicCallReader _intrinsicCalls = intrinsicCalls ??
        throw new ArgumentNullException(nameof(intrinsicCalls));

    public AddressOrigin Read(CilInstruction instruction, IReadOnlyList<AddressOrigin> origins, ByRefMethodFacts facts)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(origins);
        ArgumentNullException.ThrowIfNull(facts);
        switch (instruction.Operation)
        {
            case CilOperation.LoadStaticFieldAddress when _rooms.Read(instruction) is { } room:
                return AddressOrigin.Within(room);
            case var operation when NonNullAddresses.Pushes(operation):
                return AddressOrigin.NonNull;
            case CilOperation.Call when _intrinsicCalls.Read(instruction) is var (callee, intrinsic):
                var parameters = callee.Signature.ParameterTypes.Length;
                return intrinsic switch
                {
                    RuntimeIntrinsic.GetArrayDataReference when callee.MethodArguments is [var element] && origins.Count >= 1 &&
                        origins[^1].Source is { } array =>
                        AddressOrigin.NonNull with { Data = new ArrayDataReference(array, element) },
                    RuntimeIntrinsic.GetArrayDataReference or RuntimeIntrinsic.NonZeroAddress => AddressOrigin.NonNull,
                    RuntimeIntrinsic.UnsafeAs or RuntimeIntrinsic.UnsafeAsRefManaged when parameters >= 1 && origins.Count >= parameters &&
                        origins[^parameters].Kind == AddressOriginKind.NonNull => origins[^parameters] with { Source = null, Data = null },
                    // An element of a slot's array at an index a slot holds below its length, stepping by its element type.
                    RuntimeIntrinsic.UnsafeAdd when origins.Count >= 2 && origins[^2].Data is { } data &&
                        callee.MethodArguments is [var element] && data.Element.Equals(element) &&
                        origins[^1].Source is { } index && facts.Bounds.TryGetValue(instruction.Offset, out var holding) &&
                        holding.Contains(new ArrayIndexBound(data.Array, index)) => AddressOrigin.NonNull,
                    RuntimeIntrinsic.UnsafeAdd or RuntimeIntrinsic.UnsafeAddByteOffset when origins.Count >= 2 &&
                        origins[^2] is { Kind: AddressOriginKind.NonNull, Room: var room } &&
                        facts.Offsets.TryGetValue(instruction.Offset, out var furthest) && furthest < room =>
                        AddressOrigin.Within(room - furthest),
                    _ => AddressOrigin.Unknown,
                };
            default:
                return AddressOrigin.Unknown;
        }
    }
}
