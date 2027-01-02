// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The PackedSimd.Shuffle calls, whose indices are bytes, in instruction order.
internal sealed class VectorPairShuffleSiteFinder(IIntrinsicCallReader intrinsicCalls) : IShuffleSiteFinder
{
    private readonly IIntrinsicCallReader _intrinsicCalls = intrinsicCalls ?? throw new ArgumentNullException(nameof(intrinsicCalls));

    public ImmutableArray<ShuffleSite> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var sites = ImmutableArray.CreateBuilder<ShuffleSite>();
        for (var index = 1; index < instructions.Length; index++)
        {
            if (IsShuffle(instructions[index])) sites.Add(new ShuffleSite(index, LaneSize: 1));
        }
        return sites.ToImmutable();
    }

    private bool IsShuffle(CilInstruction instruction) =>
        _intrinsicCalls.Read(instruction) is ({ } method, RuntimeIntrinsic.PackedSimdInstruction) &&
        PackedSimdInstructions.TryGet(method.Definition, out var packed) &&
        packed.Shape == PackedSimdShape.Shuffle;
}
