// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The sums and products of two vectors of fixed-size integers, which wrap in each lane, and a vector's bytes read as another
// element type.
internal sealed class ConstantVectorFolder(IIntrinsicCallReader intrinsicCalls) : IConstantVectorFolder
{
    private readonly IIntrinsicCallReader _intrinsicCalls = intrinsicCalls ?? throw new ArgumentNullException(nameof(intrinsicCalls));

    public FoldedVector? Fold(CilInstruction call, IReadOnlyList<CilOperand.VectorBytes> constants)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(constants);
        if (constants.Count == 0 || _intrinsicCalls.Read(call) is not var (method, intrinsic))
        {
            return null;
        }
        var result = method.Signature.ReturnSignatureType;
        if (intrinsic == RuntimeIntrinsic.SimdReinterpret)
        {
            return ConstantVectorLanes.Size(result, floating: true) is null ? null : new(constants[constants.Count - 1], 1);
        }
        if (constants.Count < 2 || ConstantVectorLanes.Size(result) is not { } size)
        {
            return null;
        }
        var (first, second) = (constants[constants.Count - 2], constants[constants.Count - 1]);
        return intrinsic switch
        {
            RuntimeIntrinsic.SimdAdd => new(Lanes(first, second, size, static (left, right) => left + right), 2),
            RuntimeIntrinsic.SimdMultiply => new(Lanes(first, second, size, static (left, right) => left * right), 2),
            _ => null,
        };
    }

    // The low bits of a sum or product depend only on the low bits of its operands, so each lane is worked out in 64 bits and
    // cut to its size.
    private static CilOperand.VectorBytes Lanes(
        CilOperand.VectorBytes left, CilOperand.VectorBytes right, int size, Func<ulong, ulong, ulong> operation) =>
        new(Half(left.Low, right.Low, size, operation), Half(left.High, right.High, size, operation));

    private static long Half(long left, long right, int size, Func<ulong, ulong, ulong> operation)
    {
        var mask = ulong.MaxValue >> (64 - size * 8);
        ulong result = 0;
        for (var shift = 0; shift < 64; shift += size * 8)
        {
            result |= (operation((ulong)left >> shift, (ulong)right >> shift) & mask) << shift;
        }
        return (long)result;
    }
}
