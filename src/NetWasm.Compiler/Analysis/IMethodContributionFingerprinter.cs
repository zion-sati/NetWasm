// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

internal interface IMethodContributionFingerprinter
{
    // The fingerprint of what the method's analysis adds to the whole program.
    InputFingerprint Fingerprint(ReachableMethodAnalysis analysis);
}
