// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// Opens the constructions that the opened calls bring as well.
internal sealed class ConstructingCallOpener(ICallOpener opener, IQueryCallReader made, ICallOpener constructions) : ICallOpener
{
    private readonly ICallOpener _opener = opener ?? throw new ArgumentNullException(nameof(opener));
    private readonly IQueryCallReader _made = made ?? throw new ArgumentNullException(nameof(made));
    private readonly ICallOpener _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));

    public CilMethodBody? Open(MethodInstanceModel method, CilMethodBody body, ImmutableHashSet<int> calls)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(calls);
        if (_opener.Open(method, body, calls) is not { } opened) return null;
        var lines = body.Instructions.Where(instruction => calls.Contains(instruction.Offset)).Select(static instruction => instruction.LineOffset).ToHashSet();
        return _constructions.Open(method, opened, [.. _made.Read(opened).Where(made => made.Lines.All(lines.Contains)).SelectMany(static made => made.Calls)]) ?? opened;
    }
}
