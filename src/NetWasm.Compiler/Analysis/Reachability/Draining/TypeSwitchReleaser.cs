// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.TypeSwitches;

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

internal sealed class TypeSwitchReleaser(
    ITypeSwitchOpenings openings,
    ITypeSwitchGroupApplier groups,
    IManagedCallSiteLedgerWriter managedCallSites,
    IDependencyPathRunner paths) : ITypeSwitchReleaser
{
    private readonly ITypeSwitchOpenings _openings = openings ?? throw new ArgumentNullException(nameof(openings));
    private readonly ITypeSwitchGroupApplier _groups = groups ?? throw new ArgumentNullException(nameof(groups));
    private readonly IManagedCallSiteLedgerWriter _managedCallSites = managedCallSites ??
        throw new ArgumentNullException(nameof(managedCallSites));
    private readonly IDependencyPathRunner _paths = paths ?? throw new ArgumentNullException(nameof(paths));

    public void Release(ReachabilitySession session)
    {
        // What is added on a method's path is taken by the drainer's next pass.
        for (var ready = _openings.Take(session.State.TypeSwitches, session.TypeFactReads); !ready.IsEmpty;
             ready = _openings.Take(session.State.TypeSwitches, session.TypeFactReads))
        {
            foreach (var (method, group) in ready)
            {
                _paths.Run(session, method.Analysis.Method, (Method: method, Group: group, Applier: _groups),
                    static (session, state) => state.Applier.Apply(session, state.Method, state.Group));
                _managedCallSites.Write(session.State, method.Analysis.TypeSwitchGroups[group].Instructions.CallSites);
            }
        }
    }
}
