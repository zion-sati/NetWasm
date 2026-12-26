// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Pipeline.Warnings;

/// <summary>Tells the build the warnings of a program.</summary>
internal interface IProgramWarningReporter
{
    void Report(ImmutableArray<ProgramWarning> warnings);
}
