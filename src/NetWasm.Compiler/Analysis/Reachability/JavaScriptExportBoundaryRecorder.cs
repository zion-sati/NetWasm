// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.Reachability;

// The closure reached a JavaScript export boundary.
internal sealed class JavaScriptExportBoundaryRecorder(IJavaScriptExportFailureRooter rooter) : IJavaScriptExportBoundaryRecorder
{
    private readonly IJavaScriptExportFailureRooter _rooter = rooter ??
        throw new ArgumentNullException(nameof(rooter));

    public void Record(ReachabilitySession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.State.HasJavaScriptExportBoundary)
        {
            return;
        }
        session.State.HasJavaScriptExportBoundary = true;
        _rooter.Root(session);
    }
}
