// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal sealed class PassedTargetFinder : IPassedTargetFinder
{
    public ScopePassage Find(IReadOnlyDictionary<int, LeaveExit> exits)
    {
        var passedTo = new Dictionary<int, int>();
        foreach (var exit in exits.Values)
        {
            for (var step = 1; step < exit.Scopes.Count; step++)
            {
                var scope = exit.Scopes[step];
                passedTo[scope] = passedTo.TryGetValue(scope, out var known) && known != exit.Target ? ScopePassage.Several : exit.Target;
            }
        }
        return new ScopePassage(passedTo);
    }
}
