// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.RuntimeAsync;

// A lowered method's await of a virtual or interface call asks whichever override runs to take the call directly
// (RuntimeAsync.CallDirectVirtual, right before the call). A lowered override takes it; any other must decline it before
// it calls anything, or the first lowered method it calls for a task would take the request instead. Over the whole
// program, each such call's targets (its dispatch site's, or the method it binds) are known: every target that is not
// lowered gets RuntimeAsync.DeclineDirect as its first instruction, and a call with a target that cannot be given one (no
// body here, an intrinsic, an import, or a delegate's Invoke, which emission calls through to the delegate's target),
// or with no lowered target to take it, keeps a Normal call, its request replaced by a nop. Correctness, not an optimization: it runs in every preset. One
// scan of the program's instructions per round; a declined target or a dropped request is not rewritten again. An
// analysis held to a whole program's answers (IProgramFactRecorder.Held) keeps the requests of a method that kept one there, though
// no lowered override it reaches would take them, as long as each of its targets can decline.
internal sealed class VirtualDirectCallProgramReducer(
    IDirectRequestPlanner planner,
    IVirtualRequestDowngrader downgrader,
    IDeclineCallInserter inserter) : IReachableProgramReducer
{
    private readonly IDirectRequestPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IVirtualRequestDowngrader _downgrader = downgrader ?? throw new ArgumentNullException(nameof(downgrader));
    private readonly IDeclineCallInserter _inserter = inserter ?? throw new ArgumentNullException(nameof(inserter));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        var plan = _planner.Plan(program);
        if (plan.IsEmpty) return ImmutableDictionary<string, CilMethodBody>.Empty;

        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var name in plan.Names)
        {
            var body = plan.Bodies[name].Body;
            if (plan.Dropped.TryGetValue(name, out var positions)) body = _downgrader.Downgrade(body, positions);
            if (plan.Declining.Contains(name)) body = _inserter.Insert(body);
            result[name] = body;
        }
        return result.ToImmutable();
    }
}
