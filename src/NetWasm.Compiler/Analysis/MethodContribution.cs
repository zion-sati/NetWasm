// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// What one method adds to the whole program, and the definition it comes from; with its dispatched calls in offset order
/// where the contribution covers what it gives the receiver flow (MethodFlowContributionRecorder).
/// </summary>
internal readonly record struct MethodContribution(EntityKey Definition, InputFingerprint Fingerprint)
{
    public ImmutableArray<FlowSiteRecord> FlowSites { get; init; } = [];
}
