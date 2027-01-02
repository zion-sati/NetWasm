// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal static class UnusedCachedDelegateRuleFactory
{
    public static IMethodRewriteRule Create(
        ICachedDelegateWindowFinder windows,
        ICachedDelegateFieldClassifier cachedFields,
        ICachedDelegateReadClassifier cachedReads,
        IFieldRepository fields,
        ITypeRepository types,
        IMethodRepository methods,
        ICalleeMethodBodyReader methodBodies,
        ICalledMethodResolver calledMethods,
        IRunningBodyClassifier runningBodies,
        IOwnStaticFieldClassifier ownStatics)
    {
        var initializationTriggers = new MethodInitializationTriggerClassifier(types, new PreciseStaticConstructorClassifier(methods));
        var constructors = new PureConstructorClassifier(methodBodies, calledMethods, initializationTriggers,
            new ConstantGetterReader(methodBodies, runningBodies, initializationTriggers));
        return new UnusedCachedDelegateRule(windows, cachedFields, cachedReads,
            new StaticObjectReader(fields, types, methods, methodBodies, calledMethods, constructors, ownStatics), fields, calledMethods, new NonFallthroughEntryFinder());
    }
}
