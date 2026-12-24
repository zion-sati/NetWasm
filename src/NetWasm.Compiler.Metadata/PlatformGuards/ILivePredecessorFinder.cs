// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.PlatformGuards;

internal interface ILivePredecessorFinder
{
    // The live ways into each instruction; an outside way (-1) enters the method, each handler and each filter.
    Dictionary<int, HashSet<int>> Find(ImmutableArray<RawCilInstruction> raw, ImmutableArray<ExceptionRegion> regions,
        IReadOnlyDictionary<int, int> branches, ImmutableHashSet<int> live);
}
