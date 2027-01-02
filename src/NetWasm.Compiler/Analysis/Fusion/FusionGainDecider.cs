// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// It does when it makes fewer objects of some class.
internal sealed class FusionGainDecider(IReplaceableObjectCounter counter) : IFusionGainDecider
{
    private readonly IReplaceableObjectCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));

    public bool Gains(CilMethodBody before, CilMethodBody fused)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(fused);
        var left = _counter.Count(fused);
        return _counter.Count(before).Any(made => left.GetValueOrDefault(made.Key) < made.Value);
    }
}
