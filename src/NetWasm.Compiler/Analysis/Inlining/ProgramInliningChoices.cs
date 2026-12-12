// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Threading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

internal interface IProgramInliningChooser
{
    // Records the call as chosen; false where it already was.
    bool Choose(string caller, string callee);
}

// The calls a whole-program reduction chose to inline (FewCallSiteInliningProgramReducer), by caller and callee. The
// reduction chooses between closure builds and the resolver reads them, as a set of (caller, callee) pairs, while one
// runs, on every worker, so a choice is published whole. A call is chosen once: where the resolver still declines it,
// the next round does not choose it again.
internal sealed class ProgramInliningChoices : IProgramInliningChooser, IMembership<(string Caller, string Callee)>
{
    private ImmutableHashSet<(string Caller, string Callee)> _chosen = [];

    public bool Choose(string caller, string callee)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(callee);
        var added = false;
        ImmutableInterlocked.Update(ref _chosen, chosen =>
        {
            var next = chosen.Add((caller, callee));
            added = !ReferenceEquals(next, chosen);
            return next;
        });
        return added;
    }

    bool IMembership<(string Caller, string Callee)>.Contains((string Caller, string Callee) call) =>
        Volatile.Read(ref _chosen).Contains(call);
}
