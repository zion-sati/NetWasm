// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

// The kinds in the order they are tried: a check is of the first kind that takes it.
internal sealed class LoopCheckCollectorChain : ILoopCheckCollector
{
    private readonly ILoopCheckCollector[] _collectors;

    public LoopCheckCollectorChain(IEnumerable<ILoopCheckCollector> collectors)
    {
        ArgumentNullException.ThrowIfNull(collectors);
        _collectors = [.. collectors];
    }

    public bool Collect(LoopCheckCandidate candidate, LoopCheckSet checks) =>
        _collectors.Any(collector => collector.Collect(candidate, checks));
}
