// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Pipeline;

// What the early cutoff needs before the edited methods' contributions matter: an earlier compile, only method bodies
// changed, and method-local analysis.
internal sealed class EarlyCutoffPreconditions : IEarlyCutoffPreconditions
{
    public string? Unmet(CompilationInputObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        if (observation.Previous.Assemblies.IsEmpty)
            return "no earlier compile";
        if (!observation.Changes.IsBodiesOnly)
            return "an assembly was added, removed or changed shape";
        if (!observation.MethodLocalAnalysis)
            return "managed optimizations analyze across methods";
        return null;
    }
}
