// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Where a loop's exits meet when some of their paths end the region instead: the nearest block outside the loop that
// every exit reaches, where every path from each exit either arrives or ends in a return, a throw or a leave out of the
// allowed blocks first, without passing back through the loop. A path that ends the region needs no join, but it
// breaks post-dominance (CommonReachableBlockFinder): a loop whose condition exit can also leave its protected block,
// and whose other exit goes where the condition exit's code goes on to, had no exit to structure after and became a
// dispatcher. The nearest blocks are tried first (ExitJoinCandidateRanker), each checked by ExitJoinPathVerifier.
internal sealed class TerminatingExitJoinFinder(
    IExitJoinCandidateRanker candidates,
    IExitJoinPathVerifier paths) : ITerminatingExitJoinFinder
{
    public int? Find(ControlFlowGraph graph, IReadOnlyCollection<int> exits, ImmutableHashSet<int> loop,
        ImmutableHashSet<int> allowed)
    {
        if (exits.Count < 2 || exits.Any(exit => !allowed.Contains(exit) || loop.Contains(exit))) return null;
        foreach (var candidate in candidates.Rank(graph, exits, loop, allowed))
        {
            if (exits.All(exit => paths.Verify(graph, exit, candidate, loop, allowed))) return candidate;
        }
        return null;
    }
}
