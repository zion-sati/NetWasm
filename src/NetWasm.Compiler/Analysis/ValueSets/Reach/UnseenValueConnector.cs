// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal sealed class UnseenValueConnector(IFollowedTypeReader types, ValueFlowGraph graph) : IUnseenValueConnector
{
    private readonly IFollowedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ValueFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));

    public void Connect(ValueNodeKey node, CliTypeIdentity? type, string cause)
    {
        if (_types.Read(type) != FollowedType.No) _graph.Connect(ValueSource.Any(cause), node);
    }
}
