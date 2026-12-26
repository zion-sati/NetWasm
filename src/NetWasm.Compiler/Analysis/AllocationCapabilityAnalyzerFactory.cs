// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.GarbageCollection;

namespace NetWasm.Compiler.Analysis;

internal sealed class AllocationCapabilityAnalyzerFactory(
    IRuntimeAllocationSafepointClassifier runtimeSafepoints,
    ICollectionReturnPathAnalyzer returnPaths) :
    IAllocationCapabilityAnalyzerFactory
{
    private readonly IRuntimeAllocationSafepointClassifier _runtimeSafepoints =
        runtimeSafepoints ?? throw new ArgumentNullException(nameof(runtimeSafepoints));
    private readonly ICollectionReturnPathAnalyzer _returnPaths =
        returnPaths ?? throw new ArgumentNullException(nameof(returnPaths));

    public IAllocationCapabilityAnalyzer Create(
        ITypeRepository types,
        IFieldRepository fields,
        IMethodRepository methods,
        IRuntimeIntrinsicRegistry intrinsics,
        ITypeClassifier typeClassifier,
        IReplaceableMethodClassifier replaceable) =>
        new AllocationCapabilityAnalyzer(
            types,
            fields,
            methods,
            _runtimeSafepoints,
            intrinsics,
            typeClassifier,
            new MethodInitializationTriggerClassifier(types, new PreciseStaticConstructorClassifier(methods)),
            new StaticFieldInitializationClassifier(types, new StaticFieldAccessClassifier(),
                new StaticFieldOwnerReader(fields), new EntryStaticAccessReader(new StaticFieldAccessClassifier())),
            new ReplaceableMethodReturnPathAnalyzer(replaceable, _returnPaths), new UnconditionalSafepointClassifier());
}
