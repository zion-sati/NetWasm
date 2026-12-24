// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeSwitchGroupApplier
{
    // Adds what one comparison's group holds back to the closure, once its type's Type object can exist, and files the
    // groups inside it.
    void Apply(ReachabilitySession session, TypeSwitchMethod method, int group);
}

// A group adds what its code would have added with the rest of its method (ReachableMethodApplier): its exceptions, the
// catch types of its handlers, its instructions' facts and the types its optimized-away constructions still require.
internal sealed class TypeSwitchGroupApplier(
    IReachabilityInstructionApplier instructions,
    IReachableCatchTypeApplier catchTypes) : ITypeSwitchGroupApplier
{
    private readonly IReachableCatchTypeApplier _catchTypes = catchTypes ??
        throw new ArgumentNullException(nameof(catchTypes));

    private readonly IReachabilityInstructionApplier _instructions = instructions ??
        throw new ArgumentNullException(nameof(instructions));

    public void Apply(ReachabilitySession session, TypeSwitchMethod method, int group)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(method);
        var switches = session.State.TypeSwitches;
        switches.Open(method, group);
        var held = method.Analysis.TypeSwitchGroups[group];
        foreach (var requirement in held.Exceptions)
        {
            session.AddImplicit(requirement.Kind, requirement.TypeName);
        }
        foreach (var region in held.Regions)
        {
            if (region.CatchType is { } catchType) session.State.Types.Add(catchType);
        }
        _catchTypes.Apply(session, held.Regions);
        _instructions.Apply(session, held.Instructions);
        session.State.RequiredTypes.UnionWith(held.RequiredTypes);
        foreach (var child in method.Children[group]) switches.File(method, child);
    }
}
