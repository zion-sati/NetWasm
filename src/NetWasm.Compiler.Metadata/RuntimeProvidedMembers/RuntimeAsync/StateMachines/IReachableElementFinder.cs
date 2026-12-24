// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface IReachableElementFinder
{
    // The labels, and the instructions control reaches from the start or a handler: the others go (the resume points'
    // code that the dispatch alone reached, and code after a folded branch).
    ImmutableArray<CilBodyElement> Find(IReadOnlyList<CilBodyElement> elements, ImmutableArray<CilBodyRegion> regions);
}
