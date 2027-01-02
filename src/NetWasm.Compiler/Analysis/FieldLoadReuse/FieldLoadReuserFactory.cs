// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal static class FieldLoadReuserFactory
{
    public static IFieldLoadReuser Create(
        IControlFlowGraphBuilder graphs,
        IFieldLoadEffectsFactory effects,
        IFieldLoadKeyReader keys,
        IFieldRepository fields,
        IFieldStoreOwnerFinder storeOwners,
        IExceptionalFlowFinder exceptionalFlow,
        bool enabled)
    {
        var planner = new FieldLoadPlanner(graphs, effects, exceptionalFlow,
            new FieldLoadScanner(new AddressTakenVariableFinder()),
            new FieldLoadReadFinder(fields, keys),
            new FieldLoadStoreFinder(fields, keys, storeOwners),
            new AvailableFieldReadFinder(new FieldLoadAvailabilityTransfer(), new ReversePostorderPlacer()));
        return new FieldLoadReuser(planner,
            new LoopEntryReadAdder(new LoopEntryReadFinder(new MethodBranchLayoutReader(new NonFallthroughEntryFinder())),
                new LoopEntryReadWriter(), planner),
            new FieldLoadCacheWriter(),
            enabled);
    }
}
