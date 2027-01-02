// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// It runs the targets whose receiver type running code has made an object of. The calls that share one target list share one
// set of arguments, one result and one end, the list's hub, so the list is read once.
internal sealed class DispatchedCallFollower(
    IEntryLookup<string, DispatchTargetList> targets,
    IFollowedTypeReader types,
    ReceiverTypes receivers,
    IDispatchTargetConnector connector,
    ValueFlowGraph graph) : ICallFollower
{
    private readonly IEntryLookup<string, DispatchTargetList> _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IFollowedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ReceiverTypes _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly IDispatchTargetConnector _connector = connector ?? throw new ArgumentNullException(nameof(connector));
    private readonly ValueFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    private readonly Dictionary<object, string> _hubs = new(ReferenceEqualityComparer.Instance);

    public void Follow(ValueCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        var (list, targets) = _targets.Required(call.Site);
        var isNew = !_hubs.TryGetValue(list, out var known);
        var hub = known ?? $"hub#{_hubs.Count}";
        if (isNew) _hubs.Add(list, hub);
        Connect(call, hub, isNew);
        if (!isNew) return;
        foreach (var target in targets) _receivers.WhenMade(target.ReceiverType, () => _connector.Connect(hub, target.Method));
    }

    private void Connect(ValueCall call, string hub, bool isNew)
    {
        _graph.Connect(ValueSource.Of(ValueNodeKey.End(hub)), ValueNodeKey.End(call.Site));
        var parameters = call.Callee.Signature.ParameterSignatureTypes;
        for (var index = 0; index < parameters.Length; index++)
        {
            var argument = new ValueNodeKey(ValueNodeKind.Argument, hub, index);
            if (_types.Read(parameters[index]) != FollowedType.No)
                _graph.Connect(ValueSource.Of(new(ValueNodeKind.Argument, call.Site, index)), argument);
            else if (isNew)
                _graph.Connect(ValueSource.Any("an argument of a type the analysis does not follow"), argument);
        }
        if (_types.Read(call.Callee.Signature.ReturnSignatureType) != FollowedType.No)
            _graph.Connect(ValueSource.Of(new(ValueNodeKind.Result, hub)), new(ValueNodeKind.Result, call.Site));
    }
}
