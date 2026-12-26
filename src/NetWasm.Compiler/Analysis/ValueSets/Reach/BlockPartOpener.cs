// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal sealed class BlockPartOpener(
    IFieldOpener fields,
    IEdgeOpener edges,
    IClassConstructorStarter classConstructors,
    IMadeTypeRecorder made,
    IReadOnlyDictionary<ValueCallKind, ICallFollower> calls) : IBlockPartOpener
{
    private readonly IFieldOpener _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IEdgeOpener _edges = edges ?? throw new ArgumentNullException(nameof(edges));
    private readonly IClassConstructorStarter _classConstructors = classConstructors ?? throw new ArgumentNullException(nameof(classConstructors));
    private readonly IMadeTypeRecorder _made = made ?? throw new ArgumentNullException(nameof(made));
    private readonly IReadOnlyDictionary<ValueCallKind, ICallFollower> _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public void Open(ValueBlockPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        foreach (var field in part.Fields) _fields.Open(field);
        foreach (var edge in part.Edges) _edges.Open(edge);
        foreach (var type in part.StaticTypes) _classConstructors.Start(type);
        foreach (var type in part.Constructed) _made.Record(type);
        foreach (var call in part.Calls) _calls[call.Kind].Follow(call);
    }
}
