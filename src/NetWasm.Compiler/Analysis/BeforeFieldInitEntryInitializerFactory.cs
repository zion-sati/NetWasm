// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis;

internal static class BeforeFieldInitEntryInitializerFactory
{
    public static IBeforeFieldInitEntryInitializer Create(
        IControlFlowGraphBuilder graphs,
        ITypeRepository types,
        IMethodRepository methods,
        IStaticFieldAccessClassifier accesses,
        IStaticFieldOwnerReader owners,
        IEntryStaticAccessReader entries,
        bool enabled)
    {
        var initializations = new TypeInitializationReader(types, methods);
        var pending = new PendingInitializationDecider(initializations);
        var unobservable = new UnobservableInstructionClassifier();
        var checks = new InitializationCheckWriter();
        return new BeforeFieldInitEntryInitializer(graphs, accesses, owners, entries, initializations,
            new OwnTypeTriggerDecider(initializations), new DepthFirstWalker(),
            new EntryCheckPlanner(accesses, owners, pending, unobservable, initializations),
            new FirstStaticAccessFinder(accesses, owners, pending, unobservable),
            new LoopCheckPlanner(owners, initializations, new RepeatableTestDecider(), checks), checks, enabled);
    }
}
