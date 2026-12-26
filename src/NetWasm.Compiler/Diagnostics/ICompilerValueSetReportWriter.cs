// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets;

namespace NetWasm.Compiler.Diagnostics;

internal interface ICompilerValueSetReportWriter
{
    void Write(CompilerOptions options, ValueSetReport? report);
}
