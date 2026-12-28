// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// An attempt that fuses nothing leaves the next one the same body, whose rounds then come out the same.
internal sealed class RememberedRounds(IInliningRounds rounds) : IInliningRounds
{
    private readonly IInliningRounds _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly ConditionalWeakTable<CilMethodBody, CilMethodBody> _results = [];

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (_results.TryGetValue(method.Body, out var known)) return known;
        var body = _rounds.Inline(method);
        _results.AddOrUpdate(method.Body, body);
        return body;
    }
}
