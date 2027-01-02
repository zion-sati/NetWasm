// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

// The root map, with the targets of each dispatched call that never collect.
public sealed class IdleTargetRootMapAnalyzer(IRootMapAnalyzer inner, IIdleTargetReader targets) : IRootMapAnalyzer
{
    private readonly IRootMapAnalyzer _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IIdleTargetReader _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public MethodRootMap Analyze(RootMapAnalysisRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var map = _inner.Analyze(request);
        if (map.Safepoints.IsEmpty) return map;
        var safepoints = map.Safepoints.ToBuilder();
        foreach (var block in request.Method.ControlFlow.Graph.Blocks)
        {
            foreach (var instruction in block.Instructions)
            {
                if (!map.Safepoints.TryGetValue(instruction.Offset, out var point)) continue;
                var idle = _targets.Read(new(request.Method, block.Index, instruction, request.AllocatingMethods,
                    request.AllocatingConstructedMethods));
                if (!idle.IsEmpty) safepoints[instruction.Offset] = point with { IdleTargets = idle };
            }
        }
        return map with { Safepoints = safepoints.ToImmutable() };
    }
}
