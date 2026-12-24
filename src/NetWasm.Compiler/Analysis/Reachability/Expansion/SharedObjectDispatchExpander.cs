// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal sealed class SharedObjectDispatchExpander(
    ISharedObjectDispatchResolver sharedObjectDispatch,
    IObjectDispatchSharing objectDispatchSharing) : ISharedObjectDispatchExpander
{
    private readonly ISharedObjectDispatchResolver _sharedObjectDispatch = sharedObjectDispatch ??
        throw new ArgumentNullException(nameof(sharedObjectDispatch));
    private readonly IObjectDispatchSharing _objectDispatchSharing = objectDispatchSharing ??
        throw new ArgumentNullException(nameof(objectDispatchSharing));

    public void Expand(ReachabilitySession session)
    {
        var demanded = session.State.DispatchDeclarations
            .Where(pair => pair.Value.Operation == CilOperation.CallVirtual &&
                pair.Value.ReceiverBound is null &&
                !session.State.SharedObjectDispatch.ContainsKey(pair.Value.Declaration.CanonicalName) &&
                // An unbounded site reaches every target of its slot use.
                session.State.DispatchTargets.TryGetValue(
                    new DispatchSlot(pair.Value.Operation, pair.Value.Declaration.CanonicalName),
                    out var siteTargets) &&
                _objectDispatchSharing.Shares(siteTargets.Count))
            .Select(pair => pair.Value.Declaration)
            .DistinctBy(declaration => declaration.CanonicalName)
            .ToArray();
        foreach (var declaration in demanded)
        {
            if (_sharedObjectDispatch.Resolve(declaration) is { } helper)
            {
                session.State.SharedObjectDispatch.Add(declaration.CanonicalName, helper);
                session.VisitGenerated(CilOperation.Call, helper);
            }
        }
    }
}
