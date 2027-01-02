// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Objects;

// The object is one of each of its base classes too.
internal sealed class MadeClassRecorder(
    IMadeTypeRecorder types,
    IBaseTypeChainReader chains,
    IMembership<EntityKey> constructed,
    ValueFlowGraph graph) : IMadeTypeRecorder
{
    private readonly IMadeTypeRecorder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IBaseTypeChainReader _chains = chains ?? throw new ArgumentNullException(nameof(chains));
    private readonly IMembership<EntityKey> _constructed = constructed ?? throw new ArgumentNullException(nameof(constructed));
    private readonly ValueFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    private readonly HashSet<EntityKey> _made = [];

    public void Record(CliTypeIdentity type)
    {
        _types.Record(type);
        foreach (var made in _chains.Read(type))
        {
            if (!_made.Add(made)) break;
            if (_constructed.Contains(made)) _graph.Connect(ValueSource.Object, ValueNodeKey.Made(made));
        }
    }
}
