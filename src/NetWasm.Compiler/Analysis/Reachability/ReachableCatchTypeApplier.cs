// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability;

// The catch types of the handlers that can run: each catch's exception can be made and caught.
internal sealed class ReachableCatchTypeApplier : IReachableCatchTypeApplier
{
    public void Apply(ReachabilitySession session, ImmutableArray<CilExceptionRegion> regions)
    {
        ArgumentNullException.ThrowIfNull(session);
        foreach (var region in regions)
        {
            if (region.CatchTypeIdentity is not { } identity)
                continue;
            if (identity.ContainsGenericParameters)
                throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.UnsupportedMetadata, "An executable catch type must be closed."));
            session.AddRuntimeType(identity);
            session.AddConstructedType(identity);
        }
    }
}
