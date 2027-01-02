// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

internal sealed class DecidedCodeAnalyzer(IReachableMethodAnalyzer methods) : IDecidedCodeAnalyzer
{
    private readonly IReachableMethodAnalyzer _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public ReachableMethodAnalysis Analyze(MethodInstanceModel method, CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        return _methods.Analyze(new(method) { RewrittenBody = body, IsSettled = true, ComparisonsAreDecided = true });
    }
}
