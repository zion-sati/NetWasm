// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The Shuffle and ShuffleNative calls of 16-byte vectors whose indices have a fixed lane size, in instruction order. Indices
// of native-sized integers are no site: their lane size is the target's.
internal sealed class ShuffleSiteFinder(IIntrinsicCallReader intrinsicCalls) : IShuffleSiteFinder
{
    private readonly IIntrinsicCallReader _intrinsicCalls = intrinsicCalls ?? throw new ArgumentNullException(nameof(intrinsicCalls));

    public ImmutableArray<ShuffleSite> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var sites = ImmutableArray.CreateBuilder<ShuffleSite>();
        for (var index = 1; index < instructions.Length; index++)
        {
            if (LaneSize(instructions[index]) is { } laneSize) sites.Add(new ShuffleSite(index, laneSize));
        }
        return sites.ToImmutable();
    }

    // The lane size in bytes of a Shuffle or ShuffleNative of 16-byte vectors whose indices have a fixed size.
    private int? LaneSize(CilInstruction instruction) =>
        _intrinsicCalls.Read(instruction) is ({ } method, RuntimeIntrinsic.SimdShuffle) &&
        method.Signature.ParameterSignatureTypes is [_, var indices]
            ? ConstantVectorLanes.Size(indices)
            : null;
}
