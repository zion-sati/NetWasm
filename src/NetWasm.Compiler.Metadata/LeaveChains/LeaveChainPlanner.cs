// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal sealed class LeaveChainPlanner : ILeaveChainPlanner
{
    private readonly IExceptionScopeFinder _scopes;
    private readonly IInnermostScopeFinder _innermost;
    private readonly IMultiScopeLeaveFinder _leaves;
    private readonly IPassedTargetFinder _passed;
    private readonly ILaterGroupLeaveFilter _laterGroups;
    private readonly IChainHopSelector _hops;

    public LeaveChainPlanner(
        IExceptionScopeFinder scopes,
        IInnermostScopeFinder innermost,
        IMultiScopeLeaveFinder leaves,
        IPassedTargetFinder passed,
        ILaterGroupLeaveFilter laterGroups,
        IChainHopSelector hops)
    {
        _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
        _innermost = innermost ?? throw new ArgumentNullException(nameof(innermost));
        _leaves = leaves ?? throw new ArgumentNullException(nameof(leaves));
        _passed = passed ?? throw new ArgumentNullException(nameof(passed));
        _laterGroups = laterGroups ?? throw new ArgumentNullException(nameof(laterGroups));
        _hops = hops ?? throw new ArgumentNullException(nameof(hops));
    }

    public ChainPlan? Plan(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilExceptionRegion> regions)
    {
        if (regions.IsEmpty || !instructions.Any(instruction => instruction.Operation == CilOperation.Leave))
        {
            return null;
        }
        var scopes = _scopes.Find(regions);
        var exits = _leaves.Find(instructions, scopes, _innermost.Find(instructions, scopes));
        // A scope passed on the way to two targets keeps its leaves as they are: one exit per scope is the shape that keeps
        // the structurer's continuations local (a state machine's), and a nested group with two continuations has none to
        // dispatch between them, so the passage counts every leave, before the later groups' are set aside.
        var passage = _passed.Find(exits);
        var hops = _hops.Select(instructions, _laterGroups.Filter(exits, scopes, regions), passage);
        return hops.FirstHops.Count == 0 ? null : new ChainPlan(scopes, hops);
    }
}
