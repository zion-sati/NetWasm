// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>A method analyzed alone, as it was written and once the program's reductions of it leave it as it is, and what it adds to the program.</summary>
internal sealed record SettledMethod(ManagedMethodBody Written, ReachableMethodAnalysis Analysis, InputFingerprint Contribution)
{
    // Whether the program's reductions rewrote it.
    public bool IsReduced { get; init; }

    // Whether a full compile, with the whole program in view, may give it another body.
    public bool IsUndecided { get; init; }
}
