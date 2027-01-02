// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

// A member runs its target through a call, and an intrinsic has no function to call: call sites expand it in place. For
// a member object declares, CoreLib's shared body stands in: its virtual call has the code of every receiver, a struct's
// own equality included. Any other intrinsic target gets the body a delegate to it runs.
internal sealed class MemberDispatchTargetExpander(
    IDispatchTargetResolver targets,
    IDispatchTargetBodyClassifier bodies,
    ISharedObjectDispatchResolver sharedBodies) : IMemberDispatchTargetExpander
{
    private readonly IDispatchTargetResolver _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IDispatchTargetBodyClassifier _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly ISharedObjectDispatchResolver _sharedBodies = sharedBodies ??
        throw new ArgumentNullException(nameof(sharedBodies));

    public ImmutableArray<DispatchTargetModel> Expand(ReachabilitySession session, MethodInstanceModel member)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(member);
        var resolved = session.State.AllocatedTypes
            .OrderBy(type => type.CanonicalName, StringComparer.Ordinal)
            .Select(type => _targets.Resolve(member, type))
            .OfType<DispatchTargetModel>()
            .DistinctBy(target => (target.ReceiverType.CanonicalName, target.Method.CanonicalName))
            .ToArray();
        var reached = ImmutableArray.CreateBuilder<DispatchTargetModel>(resolved.Length);
        foreach (var target in resolved)
        {
            var hasBody = _bodies.RunsAsBody(target.Method);
            if (!hasBody && _sharedBodies.Resolve(member) is { } sharedBody)
            {
                session.VisitGenerated(CilOperation.Call, sharedBody);
                reached.Add(target with { Method = sharedBody });
                continue;
            }
            session.VisitGenerated(CilOperation.CallVirtual, target.Method);
            if (!hasBody) session.AddCallable(target.Method);
            reached.Add(target);
        }
        return reached.MoveToImmutable();
    }
}
