// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

internal static class BoxedLocalRulesFactory
{
    public static IMethodRewriteRule[] Create(
        ICalledMethodResolver calledMethods,
        IDispatchTargetResolver dispatchTargets,
        ICalleeMethodBodyReader methodBodies,
        ITypeDefinitionResolver typeDefinitions,
        INonNullBodyFlow nonNull)
    {
        var boxes = new BoxedStructReader(new NullableTypeResolver());
        var entries = new NonFallthroughEntryFinder();
        var uses = new LocalUseReader();
        return
        [
            new PassedBoxRewriter(boxes, entries, uses),
            new BoxStoreRewriter(boxes, entries),
            new BoxedLocalRewriter(new BoxedLocalFinder(
                calledMethods,
                new ReceiverReferenceClassifier(new AddressCarrierClassifier(typeDefinitions)),
                boxes,
                new ExactTargetResolver(dispatchTargets, methodBodies),
                entries,
                uses,
                nonNull)),
        ];
    }
}
