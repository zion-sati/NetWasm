// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface ISlotTargetFinder
{
    // What the types answer calls of each slot use that the sites have with, by the receivers' names. A slot use that none of them
    // answers is not there. Types passed again in the same collection are the same types: a collection passed once is never changed.
    IReadOnlyDictionary<DispatchSlot, ImmutableArray<DispatchTargetModel>> Find(IReadOnlyCollection<ReachabilityDispatch> sites,
        IReadOnlyCollection<CliTypeIdentity> allocatedTypes);
}
