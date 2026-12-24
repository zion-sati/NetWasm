// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// A rewritten body's calls, with each call its body made when the reduction began to a method it no longer calls as
// often. The chain takes a later optimization's change to a method only where no earlier one changed it
// (ReachableProgramReductionChain), so it can take this reduction's specialization of a callee without its rewrite
// of the caller: the caller's other body then still makes the call. A call the rewrite keeps passes the same values
// in either body (the rewrite holds for what the callers pass), so its rewritten evaluation stands, and a value the
// rewrite made known still specializes the callee in this reduction; a call it removed (folded to its result, or on
// a branch the rewrite decided) is kept as it was, until a closure shows which body was taken. Calls carry no site,
// so a removal is a target called fewer times; a body that copied in a method it did not before may call a target
// again from the copy, so it keeps all its calls as they were.
internal sealed class RemovedCallKeeper : IRemovedCallKeeper
{
    public MethodCalls Keep(MethodCalls started, MethodCalls rewritten)
    {
        if (!rewritten.Body.Body.InlinedMethods.IsSubsetOf(started.Body.Body.InlinedMethods))
        {
            return rewritten with { Calls = [.. started.Calls, .. rewritten.Calls], Targets = [.. started.Targets, .. rewritten.Targets] };
        }
        var remaining = new Dictionary<int, int>();
        foreach (var places in started.Targets)
        {
            foreach (var place in places ?? []) remaining[place] = remaining.GetValueOrDefault(place) + 1;
        }
        foreach (var places in rewritten.Targets)
        {
            foreach (var place in places ?? []) remaining[place] = remaining.GetValueOrDefault(place) - 1;
        }
        if (remaining.Values.All(static count => count <= 0)) return rewritten;
        var keptCalls = rewritten.Calls.ToBuilder();
        var keptTargets = new List<int[]?>(rewritten.Targets);
        for (var call = 0; call < started.Calls.Length; call++)
        {
            // Only the targets that lost a call: the others' calls all remain, with their rewritten evaluations.
            if (started.Targets[call] is not { } places ||
                places.Where(place => remaining[place] > 0).ToArray() is not { Length: > 0 } removed)
            {
                continue;
            }
            keptCalls.Add(started.Calls[call]);
            keptTargets.Add(removed);
        }
        return rewritten with { Calls = keptCalls.ToImmutable(), Targets = [.. keptTargets] };
    }
}
