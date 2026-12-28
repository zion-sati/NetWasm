// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Devirtualization;

internal static class ExactClassCallRewriterFactory
{
    public static IMethodRewriteRule Create(
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        ICalledMethodResolver calledMethods,
        IDelegateMethodClassifier delegateMethods,
        IDispatchTargetResolver dispatchTargets,
        ICalleeMethodBodyReader methodBodies,
        IFieldRepository fields,
        ISoleRuntimeTypeClassifier soleTypes,
        INonNullBodyFlow nonNull) =>
        new ExactClassCallRewriter(
            calledMethods,
            delegateMethods,
            TypeFactRuleFactory.Analyzer(graphs, stacks, calledMethods, fields),
            TypeFactRuleFactory.Reader(calledMethods, soleTypes),
            new ExactTargetResolver(dispatchTargets, methodBodies),
            nonNull);
}
