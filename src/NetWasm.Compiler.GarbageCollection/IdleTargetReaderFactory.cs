// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.GarbageCollection;

public sealed class IdleTargetReaderFactory(IRuntimeAllocationSafepointClassifier runtimeSafepoints) : IIdleTargetReaderFactory
{
    private readonly IRuntimeAllocationSafepointClassifier _runtimeSafepoints =
        runtimeSafepoints ?? throw new ArgumentNullException(nameof(runtimeSafepoints));

    public IIdleTargetReader Create(ITypeRepository types, IMethodRepository methods,
        IEntryLookup<string, DispatchCallSiteModel> dispatchCallSites, bool severalMayCollect) =>
        new IdleTargetReader(dispatchCallSites, new CollectingTargetClassifier(_runtimeSafepoints,
            new MethodInitializationTriggerClassifier(types, new PreciseStaticConstructorClassifier(methods)),
            new TypeInitializerAllocationClassifier(types, methods)), severalMayCollect);
}
