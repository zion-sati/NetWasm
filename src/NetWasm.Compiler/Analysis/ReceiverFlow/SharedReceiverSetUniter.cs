// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// Unites each two sets once, and shares the union as every equal set is. Many calls add the same few receivers to the
// same set, so the sets are looked up by reference.
internal sealed class SharedReceiverSetUniter(IReceiverSetSharer sets) : IReceiverSetUniter
{
    private readonly IReceiverSetSharer _sets = sets ?? throw new ArgumentNullException(nameof(sets));
    private readonly Dictionary<(ImmutableHashSet<CliTypeIdentity> Receivers, ImmutableHashSet<CliTypeIdentity> Added),
        ImmutableHashSet<CliTypeIdentity>> _unions = [];

    public ImmutableHashSet<CliTypeIdentity> Unite(ImmutableHashSet<CliTypeIdentity> receivers,
        ImmutableHashSet<CliTypeIdentity> added)
    {
        ArgumentNullException.ThrowIfNull(receivers);
        ArgumentNullException.ThrowIfNull(added);
        if (added.IsEmpty || ReferenceEquals(receivers, added)) return receivers;
        if (_unions.TryGetValue((receivers, added), out var known)) return known;
        var union = receivers.Union(added);
        if (!ReferenceEquals(union, receivers)) union = _sets.Share(union);
        _unions.Add((receivers, added), union);
        return union;
    }
}
