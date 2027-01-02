// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A bool or a small enum keeps the low bits.
internal sealed class KeptValueReader(IFollowedTypeReader types) : IKeptValueReader
{
    private readonly IFollowedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));

    public ValueSlot Read(ValueWalk walk, ValueSlot value, CliTypeIdentity? type)
    {
        ArgumentNullException.ThrowIfNull(walk);
        return _types.Read(type) == FollowedType.Narrow
            ? walk.After(value, ValueTransform.Narrow) with { Constant = value.Constant is >= 0 and < ValueSet.Count ? value.Constant : null }
            : value;
    }
}
