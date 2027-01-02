// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class KeptSuspensionReader : IKeptSuspensionReader
{
    public FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Read(CompilationInputObservation inputs, FrozenDictionary<string, ImmutableArray<SuspensionPoint>> written)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(written);
        if (inputs.StartsAgain) return written;
        var suspensions = new Dictionary<string, ImmutableArray<SuspensionPoint>>(inputs.Previous.Suspensions, StringComparer.Ordinal);
        foreach (var (method, points) in written) suspensions[method] = points;
        return suspensions.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
