// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Diagnostics;
using NetWasm.Compiler.Analysis.Reachability.Draining;

namespace NetWasm.Compiler.Analysis.Reachability;

internal sealed class ReachabilityQueueDrainer(
    IPendingMethodAdmitter admitter,
    IAnalyzedMethodPublisher publisher,
    IPendingDispatchResolver dispatches,
    ITypeSwitchReleaser typeSwitches,
    IReachabilityClosureObserver closureObserver,
    IReachabilityProgressObserver progressObserver) : IReachabilityQueueDrainer
{
    private readonly IPendingMethodAdmitter _admitter = admitter ?? throw new ArgumentNullException(nameof(admitter));
    private readonly IAnalyzedMethodPublisher _publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));
    private readonly IPendingDispatchResolver _dispatches = dispatches ?? throw new ArgumentNullException(nameof(dispatches));
    private readonly ITypeSwitchReleaser _typeSwitches = typeSwitches ?? throw new ArgumentNullException(nameof(typeSwitches));
    private readonly IReachabilityClosureObserver _closureObserver = closureObserver ??
        throw new ArgumentNullException(nameof(closureObserver));
    private readonly IReachabilityProgressObserver _progressObserver = progressObserver ??
        throw new ArgumentNullException(nameof(progressObserver));

    public void Drain(ReachabilitySession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        while (session.State.Pending.Count != 0 || session.State.PendingDispatches.Count != 0 ||
               session.IntrinsicAddressBodies.Count != 0 || session.State.TypeSwitches.HasWork(session.TypeFactReads))
        {
            var iterationStarted = Stopwatch.GetTimestamp();
            var methodPublicationTicks = 0L;
            var methodRequests =
                ImmutableArray.CreateBuilder<ReachableMethodRequest>(session.State.Pending.Count);
            _admitter.Admit(session, methodRequests);
            foreach (var analysis in session.MethodAnalysis.Batches.Analyze(
                         methodRequests.ToImmutable()))
            {
                var publicationStarted = Stopwatch.GetTimestamp();
                _publisher.Publish(session, analysis);
                methodPublicationTicks +=
                    Stopwatch.GetTimestamp() - publicationStarted;
                _progressObserver.Observe(session.State);
            }

            var dispatchStarted = Stopwatch.GetTimestamp();
            var dispatched = _dispatches.Resolve(session);
            _typeSwitches.Release(session);
            var dispatchPublicationTicks = Stopwatch.GetTimestamp() - dispatchStarted;

            _closureObserver.Observe(new ReachabilityClosureObservation(
                methodRequests.Count,
                Stopwatch.GetElapsedTime(0, methodPublicationTicks),
                dispatched.Dispatched,
                dispatched.Resolved,
                Stopwatch.GetElapsedTime(0, dispatchPublicationTicks),
                Stopwatch.GetElapsedTime(iterationStarted)));
        }
    }
}
