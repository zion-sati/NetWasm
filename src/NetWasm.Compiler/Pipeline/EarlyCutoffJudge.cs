// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline;

// Whether the early cutoff applies: only bodies changed, and every analyzed instance of an edited method adds to the
// program what it added last time, so nothing beyond the edited methods' own code can differ from the last compile's module.
internal sealed class EarlyCutoffJudge(IEarlyCutoffPreconditions preconditions) : IEarlyCutoffJudge
{
    private readonly IEarlyCutoffPreconditions _preconditions =
        preconditions ?? throw new ArgumentNullException(nameof(preconditions));

    public EarlyCutoffVerdict Judge(CompilationInputObservation observation, CompilationInputs current)
    {
        ArgumentNullException.ThrowIfNull(observation);
        ArgumentNullException.ThrowIfNull(current);
        if (_preconditions.Unmet(observation) is { } unmet)
            return new(false, unmet);
        var edited = EditedContributions.Bodies(observation.Changes);
        if (edited.Count == 0)
            return new(true, "nothing changed");
        var contributions = EditedContributions.Compare(edited, observation.Previous.Contributions, current.Contributions);
        if (contributions.Obstacle is { } obstacle)
            return new(false, obstacle);
        return new(true, $"{contributions.Kept} analyzed instances of {edited.Count} edited bodies keep their contributions");
    }
}
