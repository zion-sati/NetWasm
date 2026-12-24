// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Reachability;

// Roots the offer once the program has both a JavaScript export boundary and JSException's error constructor.
internal sealed class JavaScriptExportFailureRooter(IJavaScriptConversionResolver conversions) : IJavaScriptExportFailureRooter
{
    private readonly IJavaScriptConversionResolver _conversions = conversions ??
        throw new ArgumentNullException(nameof(conversions));

    public void Root(ReachabilitySession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.State.HasJavaScriptExportBoundary || !session.State.ProducesJavaScriptErrors)
        {
            return;
        }
        var offer = _conversions.Resolve(JavaScriptConversion.ExportFailure);
        if (session.State.JavaScriptConversions.TryAdd(JavaScriptConversion.ExportFailure, offer))
        {
            session.EnqueueGenerated(offer);
        }
    }
}
