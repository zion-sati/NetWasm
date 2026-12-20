// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

// What the moved reads of the loops around a loop proved: slots not null and types initialized.
internal sealed record HoistedReadFacts(ImmutableHashSet<Slot> NonNull, ImmutableHashSet<string> Initialized)
{
    public static readonly HoistedReadFacts None = new([], []);

    public HoistedReadFacts With(List<InvariantRun> runs) => new(
        NonNull.Union(runs.SelectMany(static run => run.Receivers)),
        Initialized.Union(runs.SelectMany(static run => run.Statics)));
}
