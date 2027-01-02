// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// Finds a method's target by its instance, by reference, and by its name only the first time the instance is asked for.
internal sealed class FlowTargets(ReceiverFlowGraph graph)
{
    private readonly ReceiverFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    private readonly Dictionary<MethodInstanceModel, FlowTarget> _byInstance = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, FlowTarget> _byName = new(StringComparer.Ordinal);

    internal FlowTarget Get(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (_byInstance.TryGetValue(method, out var target)) return target;
        if (!_byName.TryGetValue(method.CanonicalName, out target))
        {
            target = new FlowTarget(new FlowEndNodes(_graph, method.CanonicalName, FlowNodeKind.Parameter, ReferentVariable.Parameter));
            _byName.Add(method.CanonicalName, target);
        }
        _byInstance.Add(method, target);
        return target;
    }
}
