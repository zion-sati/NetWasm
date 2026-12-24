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
        IFieldContainers containers,
        IFieldRepository fields,
        IFieldStoreOwnerFinder storeOwners,
        IExceptionalFlowFinder exceptionalFlow,
        bool enabled) =>
        new FieldLoadReuser(graphs, effects, exceptionalFlow,
            new FieldLoadScanner(new AddressTakenVariableFinder()),
            new FieldLoadReadFinder(fields, containers),
            new FieldLoadStoreFinder(fields, containers, storeOwners),
            new AvailableFieldReadFinder(new FieldLoadAvailabilityTransfer(), new ReversePostorderPlacer()),
            new FieldLoadCacheWriter(),
            enabled);
}
