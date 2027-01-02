// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

/// <summary>Nothing, for a build whose method fingerprints cover the items (MethodContributionFingerprinter).</summary>
internal sealed class NoMethodItems : IMethodItemFingerprinter
{
    public ImmutableArray<InputFingerprint> Fingerprint(ReachableMethodAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        return [];
    }
}
