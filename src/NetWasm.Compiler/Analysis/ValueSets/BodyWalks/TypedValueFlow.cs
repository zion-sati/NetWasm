// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal sealed class TypedValueFlow(IFollowedTypeReader types, IKeptValueReader kept) : ITypedValueFlow
{
    private readonly IFollowedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IKeptValueReader _kept = kept ?? throw new ArgumentNullException(nameof(kept));

    public void Flow(ValueWalk walk, ValueSlot value, ValueNodeKey target, CliTypeIdentity? type)
    {
        ArgumentNullException.ThrowIfNull(walk);
        walk.Escape(walk.Block, value);
        if (_types.Read(type) != FollowedType.No) walk.Parts.Edges.Add(new(_kept.Read(walk, value, type).Source, target));
    }
}
