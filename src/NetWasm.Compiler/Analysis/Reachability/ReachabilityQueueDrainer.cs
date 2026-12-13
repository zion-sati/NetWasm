// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.Delegates;

namespace NetWasm.Compiler.Analysis.Reachability;

internal sealed class ReachabilityQueueDrainer(
    IReachableMethodApplier methodApplier,
    IReachabilityImportApplier importApplier,
    IDispatchTargetResolver dispatchTargets,
    IManagedCallSiteLedgerWriter managedCallSites,
    ICompilerDiagnosticProvenanceBinder provenance,
    IReachabilityClosureObserver closureObserver,
    IReachabilityProgressObserver progressObserver,
    IClosureWorkOrder workOrder,
    TypeSwitches.ITypeSwitchOpenings typeSwitchOpenings,
    TypeSwitches.ITypeSwitchGroupApplier typeSwitchGroups) : IReachabilityQueueDrainer
{
    private readonly TypeSwitches.ITypeSwitchOpenings _typeSwitchOpenings = typeSwitchOpenings ??
        throw new ArgumentNullException(nameof(typeSwitchOpenings));
    private readonly TypeSwitches.ITypeSwitchGroupApplier _typeSwitchGroups = typeSwitchGroups ??
        throw new ArgumentNullException(nameof(typeSwitchGroups));
    private readonly IClosureWorkOrder _workOrder = workOrder ?? throw new ArgumentNullException(nameof(workOrder));
    private readonly IReachableMethodApplier _methodApplier = methodApplier ??
        throw new ArgumentNullException(nameof(methodApplier));
    private readonly IReachabilityImportApplier _importApplier = importApplier ??
        throw new ArgumentNullException(nameof(importApplier));
    private readonly IDispatchTargetResolver _dispatchTargets = dispatchTargets ??
        throw new ArgumentNullException(nameof(dispatchTargets));
    private readonly IManagedCallSiteLedgerWriter _managedCallSites = managedCallSites ??
        throw new ArgumentNullException(nameof(managedCallSites));
    private readonly ICompilerDiagnosticProvenanceBinder _provenance = provenance ??
        throw new ArgumentNullException(nameof(provenance));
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
            var dispatchCount = 0;
            var resolvedDispatchCount = 0;
            var methodRequests =
                ImmutableArray.CreateBuilder<ReachableMethodRequest>(session.State.Pending.Count);
            // Each pass takes what is queued as one batch, in canonical order; what a pass queues is taken by the next.
            for (var pending = new List<MethodInstanceModel>(); Take(session.State.Pending, pending, InstantiationSize, ByName) != 0;)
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
                    RunOnPath(session, methodInstance, (Discovered: discoveredMethod, Import: import, Applier: _importApplier),
                        static (session, state) =>
                        {
                            state.Discovered.Failure?.Throw();
                            state.Applier.Apply(session, state.Import);
                        });
                    if (import.IsHandled)
                    {
                        continue;
                    }
                    methodRequests.Add(discoveredMethod.Request!);
                }
            }
            for (var bodies = new List<ReachableMethodRequest>(); Take(session.IntrinsicAddressBodies, bodies, RequestSize, ByRequestName) != 0;)
            {
                methodRequests.AddRange(bodies);
            }
            foreach (var analysis in session.MethodAnalysis.Batches.Analyze(
                         methodRequests.ToImmutable()))
            {
                var publicationStarted = Stopwatch.GetTimestamp();
                RunOnPath(session, analysis.Method, (Analysis: analysis, Applier: _methodApplier),
                    static (session, state) => state.Applier.Apply(session, state.Analysis));
                _managedCallSites.Write(session.State, analysis.Instructions.CallSites);
                methodPublicationTicks +=
                    Stopwatch.GetTimestamp() - publicationStarted;
                _progressObserver.Observe(session.State);
            }

            var dispatchStarted = Stopwatch.GetTimestamp();
            for (var dispatches = new List<(DispatchSlot Slot, DispatchDeclaration Declaration, CliTypeIdentity Receiver)>();
                 Take(session.State.PendingDispatches, dispatches, DispatchSize, ByDispatchName) != 0;)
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
            // The comparisons with typeof whose type's Type object the closure can now make add what they held back, on
            // their method's path; what that adds is taken by the next pass.
            for (var ready = _typeSwitchOpenings.Take(session.State.TypeSwitches, session.TypeFactReads); !ready.IsEmpty;
                 ready = _typeSwitchOpenings.Take(session.State.TypeSwitches, session.TypeFactReads))
            {
                foreach (var (method, group) in ready)
                {
                    RunOnPath(session, method.Analysis.Method, (Method: method, Group: group, Applier: _typeSwitchGroups),
                        static (session, state) => state.Applier.Apply(session, state.Method, state.Group));
                    _managedCallSites.Write(session.State, method.Analysis.TypeSwitchGroups[group].Instructions.CallSites);
                }
            }
            var dispatchPublicationTicks = Stopwatch.GetTimestamp() - dispatchStarted;

            _closureObserver.Observe(new ReachabilityClosureObservation(
                methodRequests.Count,
                Stopwatch.GetElapsedTime(0, methodPublicationTicks),
                dispatchCount,
                resolvedDispatchCount,
                Stopwatch.GetElapsedTime(0, dispatchPublicationTicks),
                Stopwatch.GetElapsedTime(iterationStarted)));
        }
    }

    // Moves what the queue holds into the batch, in canonical order; the count moved. The order work arrives in
    // decides which generic instances the cycle cutoff keeps (the first discovered, up to its breadth), which method's
    // path a discovery records and the order the receiver flow gate files candidates in; taken in canonical order, a
    // batch gives the same closure whatever order its work was queued in. The work order (a test's shuffle) comes
    // first, so only the sort makes the closure independent of it. Smaller instantiations come first, then the rest by
    // name: the generic cycle cutoff's breadth keeps the first grown instances it meets, and discovery level by level
    // gives those to the shallow ones real programs reach. By name alone the deep ones come first ("Pair<Pair<" sorts
    // before "Pair<int"), take the breadth and multiply. Each item's size is counted once, not at every comparison.
    private int Take<T>(Queue<T> queue, List<T> batch, Func<T, int> size, Comparison<T> byName)
    {
        batch.Clear();
        while (queue.TryDequeue(out var item))
        {
            batch.Add(item);
        }
        _workOrder.Order(batch);
        var sized = new (int Size, T Item)[batch.Count];
        for (var index = 0; index < sized.Length; index++)
        {
            sized[index] = (size(batch[index]), batch[index]);
        }
        Array.Sort(sized, (first, second) =>
            first.Size != second.Size ? first.Size.CompareTo(second.Size) : byName(first.Item, second.Item));
        for (var index = 0; index < sized.Length; index++)
        {
            batch[index] = sized[index].Item;
        }
        return batch.Count;
    }

    private static int ByName(MethodInstanceModel first, MethodInstanceModel second) =>
        string.CompareOrdinal(first.CanonicalName, second.CanonicalName);

    private static int RequestSize(ReachableMethodRequest request) => InstantiationSize(request.Method);

    private static int ByRequestName(ReachableMethodRequest first, ReachableMethodRequest second) =>
        ByName(first.Method, second.Method);

    private static int InstantiationSize(MethodInstanceModel method)
    {
        var size = TypeSize(method.DeclaringType);
        foreach (var argument in method.MethodArguments)
        {
            size += TypeSize(argument);
        }
        return size;
    }

    private static int TypeSize(CliTypeIdentity type)
    {
        switch (type.Shape)
        {
            case CliTypeShape.GenericInstantiation:
                var size = 1;
                foreach (var argument in type.TypeArguments)
                {
                    size += TypeSize(argument);
                }
                return size;
            case CliTypeShape.SzArray or CliTypeShape.Array or CliTypeShape.ManagedByReference or
                CliTypeShape.UnmanagedPointer or CliTypeShape.Modified:
                return 1 + TypeSize(type.ElementType!);
            default:
                return 1;
        }
    }

    private static int DispatchSize((DispatchSlot Slot, DispatchDeclaration Declaration, CliTypeIdentity Receiver) work) =>
        TypeSize(work.Receiver) + InstantiationSize(work.Declaration.Declaration);

    private static int ByDispatchName(
        (DispatchSlot Slot, DispatchDeclaration Declaration, CliTypeIdentity Receiver) first,
        (DispatchSlot Slot, DispatchDeclaration Declaration, CliTypeIdentity Receiver) second)
    {
        var order = string.CompareOrdinal(first.Slot.Declaration, second.Slot.Declaration);
        if (order == 0) order = first.Slot.Operation.CompareTo(second.Slot.Operation);
        if (order == 0) order = string.CompareOrdinal(first.Receiver.CanonicalName, second.Receiver.CanonicalName);
        if (order == 0) order = first.Declaration.Operation.CompareTo(second.Declaration.Operation);
        if (order == 0) order = string.CompareOrdinal(first.Declaration.Declaration.CanonicalName, second.Declaration.Declaration.CanonicalName);
        if (order == 0) order = string.CompareOrdinal(first.Declaration.Caller, second.Declaration.Caller);
        return order == 0 ? first.Declaration.IlOffset.CompareTo(second.Declaration.IlOffset) : order;
    }

    // Runs one step for a method with the method's dependency path current. A failure the step raises carries that
    // path, unless it already names its own; one that does is rethrown as it is.
    private void RunOnPath<TState>(ReachabilitySession session, MethodInstanceModel method, TState state,
        Action<ReachabilitySession, TState> step)
    {
        var path = session.State.MethodDependencyPaths[method.CanonicalName];
        var source = new CompilerDiagnosticContext(method.Definition.Key, method.CanonicalName);
        var previousPath = session.CurrentDependencyPath;
        session.CurrentDependencyPath = path.Push(new(source, CompilerDependencyKind.MethodDependency));
        try
        {
            step(session, state);
        }
        catch (CompilerException failure)
        {
            var enriched = _provenance.Bind(failure, source, path);
            if (ReferenceEquals(enriched, failure)) throw;
            throw enriched;
        }
        finally
        {
            session.CurrentDependencyPath = previousPath;
        }
    }
}
