// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Contradictions;

/// <summary>
/// The finished program holds code that what it was reduced by says is not there, and the diagnostic says which. An analysis
/// that knows from the start which types the program makes, or that leaves out no code no value leads to, may do without that
/// fact (Pipeline.RepeatedAnalysisPlanner).
/// </summary>
internal sealed class UnsettledProgramException(CompilerDiagnostic diagnostic, ImmutableArray<CliTypeIdentity> madeTypes) :
    Exception((diagnostic ?? throw new ArgumentNullException(nameof(diagnostic))).Message)
{
    public CompilerDiagnostic Diagnostic { get; } = diagnostic;

    // The types a comparison was folded for and the program could make after all (ContradictedFolds).
    public ImmutableArray<CliTypeIdentity> MadeTypes { get; } = madeTypes;
}
