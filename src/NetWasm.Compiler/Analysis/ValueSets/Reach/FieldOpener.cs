// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// What the field holds besides what the program's bodies store.
internal sealed class FieldOpener(
    IUnseenFieldValueReader unseen,
    IMembership<EntityKey> alwaysSet,
    AwaitedFields awaited,
    ValueFlowGraph graph) : IFieldOpener
{
    private readonly IUnseenFieldValueReader _unseen = unseen ?? throw new ArgumentNullException(nameof(unseen));
    private readonly IMembership<EntityKey> _alwaysSet = alwaysSet ?? throw new ArgumentNullException(nameof(alwaysSet));
    private readonly AwaitedFields _awaited = awaited ?? throw new ArgumentNullException(nameof(awaited));
    private readonly ValueFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    private readonly HashSet<ValueNodeKey> _opened = [];

    public void Open(ValueField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (!_opened.Add(field.Node)) return;
        if (_unseen.Read(field) is { } cause) _graph.Connect(ValueSource.Any(cause), field.Node);
        else if (_alwaysSet.Contains(field.Definition.Key)) _awaited.Add(field.Node);
        else _graph.Connect(ValueSource.Constant(ValueSet.Zero), field.Node);
    }
}
