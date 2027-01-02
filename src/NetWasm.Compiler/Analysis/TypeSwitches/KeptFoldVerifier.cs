// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// A body a reduction rewrote after a build folded it keeps that build's fold: a later build that can make such a type
// contradicts it, because the code its comparison guarded is gone.
internal sealed class KeptFoldVerifier(IProgramContradictionRecorder contradictions, ContradictedFolds folds) : IKeptFoldVerifier
{
    private readonly IProgramContradictionRecorder _contradictions =
        contradictions ?? throw new ArgumentNullException(nameof(contradictions));
    private readonly ContradictedFolds _folds = folds ?? throw new ArgumentNullException(nameof(folds));

    // The rewritten bodies the last build analyzed, and the types whose fold a rewritten body keeps, with that body's method.
    private ImmutableDictionary<string, CilMethodBody>? _lastRewritten;
    private readonly Dictionary<CliTypeIdentity, string> _kept = [];

    public void Verify(
        TypeSwitchLedger switches,
        ImmutableDictionary<string, CilMethodBody>? rewrittenBodies,
        IReadOnlyDictionary<string, ImmutableArray<CliTypeIdentity>> lastFolds)
    {
        ArgumentNullException.ThrowIfNull(switches);
        ArgumentNullException.ThrowIfNull(lastFolds);
        Keep(rewrittenBodies, lastFolds);
        foreach (var (type, method) in _kept)
        {
            if (switches.CanMake(type))
            {
                _folds.Types.Add(type);
                _contradictions.Record(
                    $"A reduction rewrote {method} after a comparison in it with typeof({type.CanonicalName}) was folded, " +
                    $"and the program can now make that type's Type object.");
            }
        }
    }

    // The bodies the reductions rewrote since the last build from a body that build folded keep its fold.
    private void Keep(
        ImmutableDictionary<string, CilMethodBody>? rewrittenBodies,
        IReadOnlyDictionary<string, ImmutableArray<CliTypeIdentity>> lastFolds)
    {
        if (rewrittenBodies is not null)
        {
            foreach (var (name, body) in rewrittenBodies)
            {
                if (_lastRewritten is not null && _lastRewritten.TryGetValue(name, out var earlier) && ReferenceEquals(earlier, body))
                    continue;
                if (!lastFolds.TryGetValue(name, out var types)) continue;
                foreach (var type in types) _kept.TryAdd(type, name);
            }
        }
        _lastRewritten = rewrittenBodies;
    }
}
