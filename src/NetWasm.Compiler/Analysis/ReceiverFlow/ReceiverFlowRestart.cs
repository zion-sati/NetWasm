// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// Asks the receiver flow to run again in the next closure build instead of replaying the first build's admissions.
// A replay keeps what the first build admitted at each call, which holds while the reductions only simplify bodies or
// reach new code whose receivers a bound covers. A reduction that allocates objects the first build never saw and
// passes them into code the first build had already settled (a run-time attribute query's attributes, the validation
// table's attributes and Type objects, which reach Dictionary<object, ...> keys and other shared callees) does not:
// a call there keeps the receivers the first build admitted, and a receiver it lacks fails dispatch
// (InvalidCastException).
internal sealed class ReceiverFlowRestart
{
    private bool _requested;

    public void Request() => _requested = true;

    // Whether a restart was asked for since the last call; asking clears it.
    public bool Take()
    {
        var requested = _requested;
        _requested = false;
        return requested;
    }
}

// A reduction that reaches receivers the first build's flow never saw: when it changes the program, the flow runs again
// over the rebuilt program.
internal sealed class ReceiverFlowRestartingReducer(IReachableProgramReducer inner, ReceiverFlowRestart restart)
    : IReachableProgramReducer
{
    private readonly IReachableProgramReducer _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly ReceiverFlowRestart _restart = restart ?? throw new ArgumentNullException(nameof(restart));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        var changes = _inner.Reduce(program, roots);
        if (!changes.IsEmpty) _restart.Request();
        return changes;
    }
}
