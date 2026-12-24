// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

internal sealed class TerminalContinuationInliningPlanner(
    ITerminalCallSiteChecker callSites,
    ITerminalSuffixReader suffixes,
    ISuffixBranchChecker branches) :
    ITerminalContinuationInliningPlanner
{
    private readonly ITerminalCallSiteChecker _callSites = callSites ??
        throw new ArgumentNullException(nameof(callSites));
    private readonly ITerminalSuffixReader _suffixes = suffixes ??
        throw new ArgumentNullException(nameof(suffixes));
    private readonly ISuffixBranchChecker _branches = branches ??
        throw new ArgumentNullException(nameof(branches));

    public TerminalContinuationInliningPlan? Plan(
        TerminalContinuationInliningRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var body = request.CallerBody;
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(request.Inlining);
        ArgumentNullException.ThrowIfNull(request.InstructionEntryStacks);

        if ((uint)request.CallIndex >= (uint)body.Instructions.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(request));
        }

        if (!_callSites.IsTerminalCall(request) ||
            _suffixes.Read(request) is not { } suffix ||
            _branches.IsBranchedInto(body, suffix))
        {
            return null;
        }

        return new(suffix, body.Instructions.Length - 1);
    }
}
