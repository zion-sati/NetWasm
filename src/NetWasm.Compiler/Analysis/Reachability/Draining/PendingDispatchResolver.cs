// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

internal sealed class PendingDispatchResolver(
    ICanonicalBatchTaker batches,
    IDispatchTargetResolver dispatchTargets,
    IStructComparisonReacher structComparisons) : IPendingDispatchResolver
{
    private readonly ICanonicalBatchTaker _batches = batches ?? throw new ArgumentNullException(nameof(batches));
    private readonly IDispatchTargetResolver _dispatchTargets = dispatchTargets ??
        throw new ArgumentNullException(nameof(dispatchTargets));
    private readonly IStructComparisonReacher _structComparisons = structComparisons ??
        throw new ArgumentNullException(nameof(structComparisons));

    public DispatchResolutionCount Resolve(ReachabilitySession session)
    {
        var dispatchCount = 0;
        var resolvedDispatchCount = 0;
        for (var dispatches = new List<(DispatchSlot Slot, DispatchDeclaration Declaration, CliTypeIdentity Receiver)>();
             _batches.Take(session.State.PendingDispatches, dispatches, CanonicalWorkKeys.DispatchSize,
                     CanonicalWorkKeys.ByDispatchName) != 0;)
        {
            foreach (var work in dispatches)
            {
                dispatchCount++;
                // A non-virtual call dispatches on its receiver only to the method it names.
                var target = work.Declaration.Operation == CilOperation.Call
                    ? new DispatchTargetModel(work.Receiver, work.Declaration.Declaration)
                    : _dispatchTargets.Resolve(
                        work.Declaration.Declaration,
                        work.Receiver);
                if (target is null)
                {
                    continue;
                }

                resolvedDispatchCount++;

                if (!session.State.DispatchTargets.TryGetValue(work.Slot, out var targets))
                {
                    targets = new Dictionary<string, DispatchTargetModel>(
                        StringComparer.Ordinal);
                    session.State.DispatchTargets.Add(work.Slot, targets);
                }
                targets.TryAdd(target.ReceiverType.CanonicalName, target);
                // A delegate's Invoke has no body: its type's invoke helper serves it.
                if (session.IsDelegateInvoke(target.Method))
                {
                    session.State.Types.Add(target.Method.Definition.DeclaringType);
                }
                else
                {
                    var previousPath = session.CurrentDependencyPath;
                    session.CurrentDependencyPath = session.State.DispatchDependencyPaths.GetValueOrDefault(
                        work.Slot, ImmutableStack<CompilerDependencyStep>.Empty);
                    session.CurrentReceiver = work.Receiver;
                    try
                    {
                        session.VisitMethod(CilOperation.CallVirtual, target.Method);
                        _structComparisons.Reach(session, target.Method, target.ReceiverType);
                    }
                    finally
                    {
                        session.CurrentDependencyPath = previousPath;
                        session.CurrentReceiver = null;
                    }
                }
                if (work.Declaration.Operation == CilOperation.LoadVirtualFunction)
                {
                    session.AddCallable(target.Method);
                }
            }
        }
        return new(dispatchCount, resolvedDispatchCount);
    }
}
