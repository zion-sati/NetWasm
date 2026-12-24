// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;

namespace NetWasm.Compiler.Analysis.ManagedCallSites;

internal sealed class ManagedCallSiteLedgerWriter : IManagedCallSiteLedgerWriter
{
    public void Write(ReachabilityLedger ledger, ImmutableArray<ManagedCallSite> callSites)
    {
        ArgumentNullException.ThrowIfNull(ledger);

        if (callSites.IsDefaultOrEmpty)
        {
            return;
        }

        foreach (var callSite in callSites)
        {
            // One lookup a site: most are new, and a lookup then an add found each one's place twice.
            ref var existing = ref CollectionsMarshal.GetValueRefOrAddDefault(
                ledger.ManagedCallSites, callSite.Key, out var known);
            if (!known)
            {
                existing = callSite;
                continue;
            }

            if (existing != callSite)
            {
                throw new InvalidOperationException(
                    "A managed call site cannot have more than one canonical meaning.");
            }
        }
    }
}
