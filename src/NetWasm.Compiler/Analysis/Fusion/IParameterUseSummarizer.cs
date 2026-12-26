// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IParameterUseSummarizer
{
    // What the callee does with an object of exactly this type passed as the argument (as ldarg numbers them), or null
    // where the object may outlive the call, be compared, locked or passed on to a method that does any of these. A use
    // the summarizer does not know answers null.
    ParameterUseSummary? Summarize(MethodInstanceModel callee, int argument, CliTypeIdentity exactType);
}
