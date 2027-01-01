// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

public sealed class IdleTargetReader(
    IEntryLookup<string, DispatchCallSiteModel> dispatchCallSites,
    ICollectingTargetClassifier targets,
    bool severalMayCollect) : IIdleTargetReader
{
    private readonly IEntryLookup<string, DispatchCallSiteModel> _dispatchCallSites =
        dispatchCallSites ?? throw new ArgumentNullException(nameof(dispatchCallSites));
    private readonly ICollectingTargetClassifier _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public ImmutableHashSet<string> Read(RootDecisionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
            !request.Method.ControlFlow.Graph.ExceptionalSuccessors[request.Block].IsEmpty ||
            !_dispatchCallSites.TryGetValue($"{request.Method.Method.CanonicalName}@{request.Instruction.Offset:x8}", out var site) ||
            site.OpenReceivers)
        {
            return [];
        }
        var methods = site.Targets.DistinctBy(static target => target.Method.CanonicalName, StringComparer.Ordinal)
            .ToLookup(target => _targets.Collects(target, request));
        var collecting = methods[true].Count();
        return collecting == 1 || severalMayCollect && collecting > 1
            ? [.. methods[false].Select(static target => target.Method.CanonicalName)] : [];
    }
}
