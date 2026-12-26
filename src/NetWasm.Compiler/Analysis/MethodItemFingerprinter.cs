// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

/// <summary>Each item, for a hot-reload build, whose edits may use whatever the program already has.</summary>
internal sealed class MethodItemFingerprinter(
    IMethodContributionItemReader items,
    IProgramItemHasher hasher) : IMethodItemFingerprinter
{
    private readonly IMethodContributionItemReader _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public ImmutableArray<InputFingerprint> Fingerprint(ReachableMethodAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        var found = ImmutableArray.CreateBuilder<InputFingerprint>();
        _items.Read(analysis, (kind, added) =>
        {
            foreach (var name in added) found.Add(_hasher.Hash(kind, name));
        });
        return found.ToImmutable();
    }
}
