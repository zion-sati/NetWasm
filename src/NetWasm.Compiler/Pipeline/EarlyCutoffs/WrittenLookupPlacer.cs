// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class WrittenLookupPlacer : IWrittenLookupPlacer
{
    public KeptCompilation Place(KeptCompilation kept, WrittenMethods written)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(written);
        // Only a hot-reload build goes on from an edit.
        if (kept.Facts.PatchLedger is not { } ledger) return kept;
        ImmutableArray<Core.AskedMember> added = [.. written.Analyzed.Methods.SelectMany(static method => method.Body.Facts.AskedMembers).Distinct()
            .Except(kept.Plans.Program.AskedMembers).Except(ledger.AskedMembers)];
        return added.IsEmpty ? kept : kept with { Facts = kept.Facts with { PatchLedger = ledger with { AskedMembers = ledger.AskedMembers.AddRange(added) } } };
    }
}
