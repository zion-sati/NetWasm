// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Reachability;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

internal sealed class CountedFailureRooter : IJavaScriptExportFailureRooter
{
    public int Roots { get; private set; }

    public void Root(ReachabilitySession session) => Roots++;
}
