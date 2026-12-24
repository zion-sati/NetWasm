// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Analysis.InterfaceMembers;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal static class ConstrainedCallRewriterFactory
{
    public static ConstrainedCallRewriter Create(
        ITypeFinder types,
        ITypeDefinitionResolver typeDefinitions,
        IMethodRepository methods,
        IMethodInstanceResolver methodInstances,
        ISymbolFormatter symbols,
        IConstrainedCallTargetResolver targets,
        IStaticInterfaceMethodResolver staticInterfaceMethods,
        IDispatchTargetResolver dispatchTargets,
        IRuntimeIntrinsicRegistry intrinsics)
    {
        var instances = new ConstrainedInstanceBuilder(methodInstances, symbols);
        return new ConstrainedCallRewriter(
            new ConstrainedCallSiteReader(typeDefinitions, methods, targets, staticInterfaceMethods, dispatchTargets, instances),
            new ConstrainedCallPlanner(
                new InheritedToStringFinder(types, methods, symbols, instances),
                new ConstrainedInstanceBinder(instances),
                new ConstrainedCallClassifier(typeDefinitions, new ConstrainedReceiverIntrinsicChecker(intrinsics)),
                new Dictionary<ConstrainedCallKind, IConstrainedEditBuilder>
                {
                    [ConstrainedCallKind.Direct] = new DirectConstrainedEditBuilder(),
                    [ConstrainedCallKind.DefaultInterfaceBox] = new DefaultInterfaceBoxEditBuilder(),
                    [ConstrainedCallKind.ReferenceImplementationBox] = new ReferenceImplementationBoxEditBuilder(),
                }),
            new ConstrainedCallBoxer());
    }
}
