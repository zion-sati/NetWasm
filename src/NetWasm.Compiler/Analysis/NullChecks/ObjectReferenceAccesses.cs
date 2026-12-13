// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks;

internal interface IObjectReferenceAccesses
{
    // How deep beneath the top of the stack the object an instruction dereferences lies (null where it dereferences
    // none), and whether the instruction checks it for null itself.
    (int? Depth, bool Checks) Of(CilInstruction instruction);
}

// The instructions that dereference an object reference: how deep beneath the top of the stack the object lies, and
// whether the instruction checks it for null itself (a direct call does not, its callee checks its receiver; a static
// intrinsic that takes an array first checks it).
internal sealed class ObjectReferenceAccesses(ICalledMethodResolver calledMethods, IRuntimeIntrinsicRegistry intrinsics)
    : IObjectReferenceAccesses
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));

    public (int? Depth, bool Checks) Of(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.LoadArrayLength => (1, true),
        CilOperation.StoreField or CilOperation.LoadArrayElement or CilOperation.LoadArrayElementReference or
            CilOperation.LoadArrayElementAddress => (2, true),
        CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference => (3, true),
        CilOperation.LoadRectangularArrayElement or CilOperation.LoadRectangularArrayElementAddress when Rank(instruction) is { } rank =>
            (rank + 1, true),
        CilOperation.StoreRectangularArrayElement when Rank(instruction) is { } rank => (rank + 2, true),
        CilOperation.Call or CilOperation.CallVirtual when _calledMethods.Resolve(instruction) is { Definition.IsStatic: false } callee =>
            (callee.Signature.ParameterTypes.Length + 1, instruction.Operation == CilOperation.CallVirtual),
        CilOperation.Call when _calledMethods.Resolve(instruction) is { Definition.IsStatic: true, Signature.ParameterTypes.Length: > 0 and var count } callee &&
            _intrinsics.TryGetIntrinsic(callee.Definition.Key, out var intrinsic) && ChecksItsArray(intrinsic) =>
            (count, true),
        _ => (null, false),
    };

    // The static intrinsics whose emitters check their first argument, an array, for null before reading it.
    private static bool ChecksItsArray(RuntimeIntrinsic intrinsic) => intrinsic is
        RuntimeIntrinsic.GetArrayDataReference or RuntimeIntrinsic.ArrayGetValue or RuntimeIntrinsic.ArrayPrimitiveElementType;

    private static int? Rank(CilInstruction instruction) =>
        instruction.Operand is CilOperand.TypeIdentity { Value: { Shape: CliTypeShape.Array, ArrayRank: >= 2 and var rank } } ? rank : null;
}
