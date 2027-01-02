// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Core.StaticData;

/// <summary>
/// Places each piece of data after the last, except what the running program has in enough space at that alignment, which stays
/// where it is.
/// </summary>
public sealed class StaticDataAllocator(StaticDataSpace space) : IStaticDataAllocator
{
    private readonly StaticDataSpace _space = space ?? throw new ArgumentNullException(nameof(space));

    public int Allocate(StaticDataKey key, int size, int alignment)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(alignment);
        if (!_space.Kept.TryGetValue(key, out var placement) || placement.Size < size || placement.Address % alignment != 0)
        {
            placement = new(checked((_space.Next + alignment - 1) / alignment * alignment),
                checked(size + _space.Rooms.GetValueOrDefault(key.Kind)));
            _space.Next = checked(placement.Address + placement.Size);
        }
        _space.Placed.Add(new(key, placement));
        return placement.Address;
    }
}
