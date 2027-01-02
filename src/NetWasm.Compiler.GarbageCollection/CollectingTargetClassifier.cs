// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.GarbageCollection;

public sealed class CollectingTargetClassifier(
    IRuntimeAllocationSafepointClassifier runtimeSafepoints,
    IMethodInitializationTriggerClassifier initializationTriggers,
    ITypeInitializerAllocationClassifier initializerAllocations) : ICollectingTargetClassifier
{
    private readonly IRuntimeAllocationSafepointClassifier _runtimeSafepoints =
        runtimeSafepoints ?? throw new ArgumentNullException(nameof(runtimeSafepoints));
    private readonly IMethodInitializationTriggerClassifier _initializationTriggers =
        initializationTriggers ?? throw new ArgumentNullException(nameof(initializationTriggers));
    private readonly ITypeInitializerAllocationClassifier _initializerAllocations =
        initializerAllocations ?? throw new ArgumentNullException(nameof(initializerAllocations));

    public bool Collects(DispatchTargetModel target, RootDecisionRequest request)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(request);
        var method = target.Method;
        return _initializationTriggers.Classify(method.Definition) &&
                _initializerAllocations.IsAllocating(method.Definition.DeclaringType, method.DeclaringType,
                    request.AllocatingMethods, request.AllocatingConstructedMethods) ||
            _runtimeSafepoints.Classify(method) ||
            (method.IsConstructed
                ? request.AllocatingConstructedMethods.Contains(method.CanonicalName)
                : request.AllocatingMethods.Contains(method.Definition.Key));
    }
}
