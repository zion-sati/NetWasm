// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

internal interface IMethodContributionReader
{
    // A method analyzed alone's contribution, as a full compile records it, against the calls planned for it by site key.
    InputFingerprint Read(ReachableMethodAnalysis analysis, Func<string, bool> isDispatchSite);
}
