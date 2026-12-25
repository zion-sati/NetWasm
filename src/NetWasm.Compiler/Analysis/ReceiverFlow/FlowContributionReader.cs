// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>What the method adds itself and what it gives the receiver flow, as MethodFlowContributionRecorder records it.</summary>
internal sealed class FlowContributionReader(IReceiverFlowFingerprinter flow) : IMethodContributionReader
{
    private readonly IReceiverFlowFingerprinter _flow = flow ?? throw new ArgumentNullException(nameof(flow));

    public InputFingerprint Read(ReachableMethodAnalysis analysis, Func<string, bool> isDispatchSite)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        return MethodFlowContributionRecorder.Combine(analysis.Contribution, _flow.Fingerprint(analysis.Body, isDispatchSite));
    }
}
