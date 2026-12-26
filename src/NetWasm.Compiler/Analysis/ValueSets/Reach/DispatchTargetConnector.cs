// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// The hub's arguments go to the target's parameters, and the target's result to the hub's, which ends once a target does. A target's first argument is the
// object the call is made on, also where the target is static, as the helpers behind an array's collection interfaces are.
internal sealed class DispatchTargetConnector(
    IFollowedTypeReader types,
    IArgumentTypeReader arguments,
    IUnseenValueConnector unseen,
    ValueFlowGraph graph,
    RunningCode code) : IDispatchTargetConnector
{
    // Argument 0 is the object the call is made on.
    private const int FirstParameter = 1;

    private readonly IFollowedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IArgumentTypeReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IUnseenValueConnector _unseen = unseen ?? throw new ArgumentNullException(nameof(unseen));
    private readonly ValueFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    private readonly RunningCode _code = code ?? throw new ArgumentNullException(nameof(code));
    private readonly HashSet<(string Hub, string Target)> _connected = [];

    public void Connect(string hub, MethodInstanceModel target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!_connected.Add((hub, target.CanonicalName))) return;
        _unseen.Connect(ValueNodeKey.Parameter(target, 0), _arguments.Read(target, 0), "the object a call is made on");
        for (var argument = FirstParameter; argument < target.ArgumentCount; argument++)
        {
            if (_types.Read(_arguments.Read(target, argument)) != FollowedType.No)
            {
                _graph.Connect(ValueSource.Of(new(ValueNodeKind.Argument, hub, argument - FirstParameter)),
                    ValueNodeKey.Parameter(target, argument));
            }
        }
        _graph.Connect(_types.Read(target.Signature.ReturnSignatureType) == FollowedType.No
            ? ValueSource.Any("a target's result of a type the analysis does not follow")
            : ValueSource.Of(ValueNodeKey.Return(target)), new(ValueNodeKind.Result, hub));
        _graph.Connect(ValueSource.Of(ValueNodeKey.End(target)), ValueNodeKey.End(hub));
        _code.Reach(target);
    }
}
