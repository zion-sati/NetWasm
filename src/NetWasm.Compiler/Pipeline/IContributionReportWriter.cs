// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline;

internal interface IContributionReportWriter
{
    string Describe(CompilationInputs previous, CompilationInputs current, CompilationInputChanges changes);
}
