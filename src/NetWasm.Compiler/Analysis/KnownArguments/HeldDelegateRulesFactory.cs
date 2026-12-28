// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// What a method does with the delegates it holds in locals: it calls their methods, and passes them to copies of its callees.
internal static class HeldDelegateRulesFactory
{
    public static IMethodRewriteRule[] Create(
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        ICalledMethodResolver calledMethods,
        IDispatchTargetResolver dispatchTargets,
        IDelegateMethodClassifier delegateMethods,
        ITypeRelationshipClassifier relationships,
        ITypeTestDecider typeTests,
        ITypeDefinitionResolver typeDefinitions,
        ITypeFinder types,
        IFieldRepository fields,
        ICachedDelegateWindowFinder windows,
        ICachedDelegateFieldClassifier cachedFields,
        ICalleeMethodBodyReader methodBodies,
        IRuntimeIntrinsicRegistry intrinsics,
        ISymbolFormatter symbols,
        INonNullBodyFlow nonNull,
        bool copiesCallees)
    {
        var nullables = new NullableTypeResolver();
        var entries = new NonFallthroughEntryFinder();
        var handledCalls = new CompilerHandledCallClassifier(intrinsics);
        var delegateCalls = new KnownDelegateCallResolver(delegateMethods,
            new Delegates.DelegateBindingPlanner(relationships, new ManagedMethodIdentityFactory()), handledCalls, nullables,
            new FirstArgumentReadDetector(methodBodies), types, fields);
        var closureCaches = new ClosureDelegateCacheFinder(fields, cachedFields, calledMethods, entries);
        var cachedDelegates = new CachedDelegateCreationView(windows, cachedFields, closureCaches, calledMethods, entries);
        var values = new KnownArgumentValueReader(calledMethods, delegateMethods,
            new DefaultComparerSelector(typeDefinitions, types, symbols, relationships, nullables));
        KnownValueBodyAnalyzer Values(StoredSlots slots) => new(graphs, stacks, new StackSlotOriginAnalyzer(new PushedValueCounter(calledMethods)),
            new ReachingStores(slots), slots);
        var calls = new HeldDelegateCallRewriter(new HeldDelegateCallFinder(
            new InvokeCallFinder(calledMethods, delegateMethods), cachedDelegates, Values(StoredSlots.Locals), values, delegateCalls, nonNull));
        var targets = new HeldDelegateTargetRewriter(new HeldDelegateTargetFinder(calledMethods, delegateMethods, fields, closureCaches, graphs,
            new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), entries, new LocalUseReader(), new StoreReachDecider()));
        var stores = new ClosureDelegateStoreRewriter(calledMethods, delegateMethods, fields, entries);
        var unread = new UnreadClosureDelegateRewriter(closureCaches);
        if (!copiesCallees) return [calls, targets, stores, unread];
        var copies = new KnownArgumentCopyClassifier(handledCalls);
        var uses = new ComparedTypeUseFinder(
            new KnownArgumentUseFinder(calledMethods, new BranchOperandCounter(), new LoweredSwitchTestReader(), new TypeTestReader()),
            new ComparedTypeReader(calledMethods, symbols));
        return
        [
            calls,
            targets,
            stores,
            unread,
            new HeldDelegateArgumentRewriter(calledMethods, cachedDelegates, Values(StoredSlots.LocalsAndTheirStart), values,
                new KnownArgumentProfitClassifier(new CalleeArgumentUseReader(methodBodies, Values(StoredSlots.Arguments), uses), dispatchTargets,
                    copies, delegateCalls, new KnownConstantDomain(typeDefinitions), typeTests)),
        ];
    }
}
