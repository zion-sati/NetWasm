// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.GarbageCollection;

public sealed class RootDecisionClassifierFactory(
    IRuntimeAllocationSafepointClassifier runtimeSafepoints) :
    IRootDecisionClassifierFactory
{
    private readonly IRuntimeAllocationSafepointClassifier _runtimeSafepoints =
        runtimeSafepoints ?? throw new ArgumentNullException(nameof(runtimeSafepoints));

    public IRootDecisionClassifier Create(
        ITypeRepository types,
        IFieldRepository fields,
        IMethodRepository methods,
        IEntryLookup<string, DispatchCallSiteModel> dispatchCallSites,
        ITypeClassifier typeClassifier)
    {
        var triggers = new MethodInitializationTriggerClassifier(types, new PreciseStaticConstructorClassifier(methods));
        var initializers = new TypeInitializerAllocationClassifier(types, methods);
        return new RootDecisionClassifier(
            types,
            fields,
            methods,
            dispatchCallSites,
            _runtimeSafepoints,
            typeClassifier,
            triggers,
            new StaticFieldInitializationClassifier(types, new StaticFieldAccessClassifier(),
                new StaticFieldOwnerReader(fields), new EntryStaticAccessReader(new StaticFieldAccessClassifier())),
            initializers,
            new UnconditionalSafepointClassifier(),
            new ExceptionalTransferClassifier(),
            new CollectingTargetClassifier(_runtimeSafepoints, triggers, initializers));
    }
}
