// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

// Composes the runtime-async body builder. Every actor shares one member resolver and one frame layout resolver, made when
// the first body needs them.
internal static class RuntimeAsyncBodyBuilderFactory
{
    public static IRuntimeAsyncBodyBuilder Create(
        Func<IRuntimeAsyncMemberResolver> members,
        Func<IRuntimeAsyncFrameLayoutResolver> frames,
        ITypeDefinitionResolver definitions,
        ICilBodyLayout layout,
        ISymbolFormatter symbols,
        IMethodRepository methods,
        IFieldRepository fields,
        IMetadataStackTypeResolver stackTypes,
        IRuntimeAsyncSuspensionFacts suspensions,
        IRuntimeAsyncActivationGuardSelector guards,
        IRuntimeAsyncDirectSiteEmitter directSites,
        bool marksSuspendPaths = false)
    {
        var shared = new Lazy<IRuntimeAsyncMemberResolver>(members);
        var sharedFrames = new Lazy<IRuntimeAsyncFrameLayoutResolver>(frames);
        Func<IRuntimeAsyncMemberResolver> runtime = () => shared.Value;
        var rejections = new RuntimeAsyncRejectionBuilder(symbols);
        var returned = new ReturnedResultChecker(suspensions);
        var reads = new RuntimeAsyncAwaitedReadEmitter(runtime);
        var dispatch = new RuntimeAsyncDispatchEmitter();
        var restores = new RuntimeAsyncContextRestoreEmitter(runtime);
        var returns = new RuntimeAsyncSuspensionReturnEmitter(runtime, restores);
        var awaits = new RuntimeAsyncAwaitEmitter(
            runtime,
            new RuntimeAsyncCompletionCheckEmitter(runtime, reads),
            new RuntimeAsyncFrameCreationEmitter(runtime),
            new RuntimeAsyncFrameSaveEmitter(),
            new RuntimeAsyncSubscriptionEmitter(runtime),
            new RuntimeAsyncFrameRestoreEmitter(),
            new RuntimeAsyncResultTakeEmitter(runtime, reads));
        var rewriter = new RuntimeAsyncBodyRewriter(
            new RuntimeAsyncMarkRewriter(runtime, new RuntimeAsyncHandlerSkipEmitter(), dispatch),
            new RuntimeAsyncInstructionRewriter(runtime, directSites, new RuntimeAsyncCompletingAwaitEmitter(runtime),
                awaits, returns, marksSuspendPaths));
        return new RuntimeAsyncBodyBuilder(
            new RuntimeAsyncMethodReader(new RuntimeAsyncOwnerResolver(methods), new RuntimeAsyncResumerResolver(methods), stackTypes, rejections),
            new RuntimeAsyncSitePlanner(
                new RuntimeAsyncSiteFinder(runtime, CilStackTypeResolverFactory.Create(fields), new HandlerInstructionMarker(), rejections,
                    RuntimeAsyncAwaitClassifierFactory.Create()),
                new CompletingAwaitSplitter(suspensions, returned),
                new RuntimeAsyncSiteLocalAssigner(),
                new RuntimeAsyncSavedValueFinder(new ByRefLikeChecker(definitions), CilLivenessAnalyzerFactory.Create())),
            new RuntimeAsyncLocalBuilder(runtime),
            new RuntimeAsyncFrameSlotBuilder(() => sharedFrames.Value),
            new RuntimeAsyncDispatchPlanner(
                new RuntimeAsyncPointFinder(),
                new RuntimeAsyncNestedRunFinder(),
                new RuntimeAsyncEntryPlanner(),
                new RuntimeAsyncRouteFinder(),
                new RuntimeAsyncLoopSiteFinder(),
                new RuntimeAsyncHandlerSkipFinder()),
            new RuntimeAsyncCallOffsetFinder(),
            new RuntimeAsyncBodyComposer(
                new RuntimeAsyncGuardBuilder(runtime, guards, restores),
                new RuntimeAsyncPrologueEmitter(runtime),
                new RuntimeAsyncResumeEntryEmitter(runtime, dispatch),
                rewriter,
                new RuntimeAsyncExitEmitter(runtime, restores, returns, returned)),
            new RuntimeAsyncDraftAssembler(),
            layout,
            new RuntimeAsyncSuspensionDescriber(new PrecedingCodeReader()));
    }
}
