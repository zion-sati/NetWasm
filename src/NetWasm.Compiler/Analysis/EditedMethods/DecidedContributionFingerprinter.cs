// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis.EditedMethods;

// A compile that may append checks an edited method's code behind comparisons item by item, as the rest of it (DecidedMethodAnalyzer),
// so the method may compare other types than it did.
internal sealed class DecidedContributionFingerprinter(IMethodContributionFingerprinter inner) : IMethodContributionFingerprinter
{
    private readonly IMethodContributionFingerprinter _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public InputFingerprint Fingerprint(ReachableMethodAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        return _inner.Fingerprint(analysis.TypeSwitchGroups.IsEmpty ? analysis : analysis with { TypeSwitchGroups = [] });
    }
}
