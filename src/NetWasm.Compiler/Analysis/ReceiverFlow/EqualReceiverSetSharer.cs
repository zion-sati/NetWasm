// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The first set of each content stands for every equal one. Finding it reads the receivers without building a set of
// them, and what is computed for a set (a call's targets) is then computed once for all the calls that admit it: a
// generated program of 66,000 methods had 76 different sets in 5,990 copies, 17.7 million receivers.
internal sealed class EqualReceiverSetSharer : IReceiverSetSharer
{
    // By how many receivers a set has and the sum of their hash codes, which does not depend on their order.
    private readonly Dictionary<(int Count, int Hash), List<ImmutableHashSet<CliTypeIdentity>>> _sets = [];

    public ImmutableHashSet<CliTypeIdentity> Share(IReadOnlySet<CliTypeIdentity> receivers)
    {
        ArgumentNullException.ThrowIfNull(receivers);
        var hash = 0;
        foreach (var receiver in receivers) hash = unchecked(hash + receiver.GetHashCode());
        if (!_sets.TryGetValue((receivers.Count, hash), out var known)) _sets.Add((receivers.Count, hash), known = []);
        foreach (var set in known)
        {
            if (ReferenceEquals(set, receivers) || receivers.All(set.Contains)) return set;
        }
        var shared = receivers as ImmutableHashSet<CliTypeIdentity> ?? receivers.ToImmutableHashSet();
        known.Add(shared);
        return shared;
    }
}
