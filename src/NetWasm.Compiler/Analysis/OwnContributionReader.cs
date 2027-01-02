// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

/// <summary>What the method adds itself, where no call's targets depend on the receiver flow.</summary>
internal sealed class OwnContributionReader : IMethodContributionReader
{
    public InputFingerprint Read(ReachableMethodAnalysis analysis, Func<string, bool> isDispatchSite) =>
        (analysis ?? throw new ArgumentNullException(nameof(analysis))).Contribution;
}
