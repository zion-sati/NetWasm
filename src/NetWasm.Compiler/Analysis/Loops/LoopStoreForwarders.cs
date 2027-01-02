// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The loop store forwarders in turn, each for the memory of its own kind: a struct local's fields, then elements, whose
// loops the first leaves with fewer writes to memory it cannot tell apart.
internal sealed class LoopStoreForwarders(params ILoopStoreForwarder[] forwarders) : ILoopStoreForwarder
{
    private readonly ImmutableArray<ILoopStoreForwarder> _forwarders = forwarders is null
        ? throw new ArgumentNullException(nameof(forwarders))
        : [.. forwarders];

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        foreach (var forwarder in _forwarders) body = forwarder.Rewrite(body);
        return body;
    }
}
