// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NamedLocals;

// Each inlined call brings its arguments and locals, and each replaced object a local for every field, while folding and
// forwarding leave many of them without a use. The inliner counts them all against what a method may hold, so a long method
// would stop inlining with most of its locals unused. A body gets new numbers only between two rounds, when no plan holds the
// old ones.
internal sealed class UnusedLocalDropper(INamedLocalFinder named, ILocalRenumberer renumberer) : IUnusedLocalDropper
{
    private readonly INamedLocalFinder _named = named ?? throw new ArgumentNullException(nameof(named));
    private readonly ILocalRenumberer _renumberer = renumberer ?? throw new ArgumentNullException(nameof(renumberer));

    // A quarter of what inlining lets a method hold. With fewer the limit is far, and looking for unused ones gains nothing.
    internal const int ManyLocals = 256;

    public CilMethodBody Drop(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // A proof names locals by their indices, so a body that carries one keeps them.
        if (body.Locals.Length <= ManyLocals || body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null) return body;
        var slots = _named.Find(body);
        return slots.Count == body.Locals.Length ? body : _renumberer.Renumber(body, slots);
    }
}
