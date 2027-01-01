// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.Reachability.Draining;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Reachability;

internal static class ReachabilityQueueDrainerFactory
{
    public static IReachabilityQueueDrainer Create(
        IReachableMethodApplier methodApplier,
        IReachabilityImportApplier importApplier,
        IDispatchTargetResolver dispatchTargets,
        IStructComparisonReacher structComparisons,
        IManagedCallSiteLedgerWriter managedCallSites,
        ICompilerDiagnosticProvenanceBinder provenance,
        IReachabilityClosureObserver closureObserver,
        IReachabilityProgressObserver progressObserver,
        IClosureWorkOrder workOrder,
        ITypeSwitchOpenings typeSwitchOpenings,
        ITypeSwitchGroupApplier typeSwitchGroups)
    {
        var batches = new CanonicalBatchTaker(workOrder);
        var paths = new DependencyPathRunner(provenance);
        return new ReachabilityQueueDrainer(
            new PendingMethodAdmitter(batches, importApplier, paths),
            new AnalyzedMethodPublisher(methodApplier, managedCallSites, paths),
            new PendingDispatchResolver(batches, new DeclarationTargetResolver(dispatchTargets), structComparisons),
            new TypeSwitchReleaser(typeSwitchOpenings, typeSwitchGroups, managedCallSites, paths),
            closureObserver,
            progressObserver);
    }
}
