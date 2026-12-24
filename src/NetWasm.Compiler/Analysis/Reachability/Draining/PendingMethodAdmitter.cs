// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

internal sealed class PendingMethodAdmitter(
    ICanonicalBatchTaker batches,
    IReachabilityImportApplier importApplier,
    IDependencyPathRunner paths) : IPendingMethodAdmitter
{
    private readonly ICanonicalBatchTaker _batches = batches ?? throw new ArgumentNullException(nameof(batches));
    private readonly IReachabilityImportApplier _importApplier = importApplier ?? throw new ArgumentNullException(nameof(importApplier));
    private readonly IDependencyPathRunner _paths = paths ?? throw new ArgumentNullException(nameof(paths));

    public void Admit(ReachabilitySession session, ImmutableArray<ReachableMethodRequest>.Builder requests)
    {
        // Each pass takes what is queued as one batch, in canonical order; what a pass queues is taken by the next.
        for (var pending = new List<MethodInstanceModel>();
             _batches.Take(session.State.Pending, pending, CanonicalWorkKeys.InstantiationSize, CanonicalWorkKeys.ByName) != 0;)
        {
            foreach (var methodInstance in pending)
            {
                var method = methodInstance.Definition;
                session.State.MethodInstances.Add(methodInstance.CanonicalName, methodInstance);
                session.State.MethodInstanceOrder.Add(methodInstance);
                session.State.Types.Add(method.DeclaringType);
                // Every method is discovered as it is queued; a failure found then surfaces
                // here, with the method's dependency path.
                _ = session.DiscoveredRequests.Remove(methodInstance.CanonicalName, out var discoveredMethod);
                var import = discoveredMethod!.Import!;
                _paths.Run(session, methodInstance, (Discovered: discoveredMethod, Import: import, Applier: _importApplier),
                    static (session, state) =>
                    {
                        state.Discovered.Failure?.Throw();
                        state.Applier.Apply(session, state.Import);
                    });
                if (import.IsHandled)
                {
                    continue;
                }
                requests.Add(discoveredMethod.Request!);
            }
        }
        for (var bodies = new List<ReachableMethodRequest>();
             _batches.Take(session.IntrinsicAddressBodies, bodies, CanonicalWorkKeys.RequestSize, CanonicalWorkKeys.ByRequestName) != 0;)
        {
            requests.AddRange(bodies);
        }
    }
}
