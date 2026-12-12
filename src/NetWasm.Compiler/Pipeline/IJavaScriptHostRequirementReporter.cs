// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline;

internal interface IJavaScriptHostRequirementReporter
{
    void Report(ReachableProgram program, ISymbolFormatter symbols, bool javaScriptHost, bool asError);
}
