// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

// What the blocks planned so far show.
internal sealed class ByRefEvidence
{
    // The accesses none of whose addresses can be null, by offset.
    public HashSet<int> Proven { get; } = [];

    // Accesses whose addresses are non-null or slots loaded before their block stored them.
    public List<(int Block, int Offset, List<Slot> Slots)> Unproven { get; } = [];

    // How many instructions store a non-null address to each slot.
    public Dictionary<Slot, int> NonNullStores { get; } = [];

    // The blocks that dereferenced each slot's address or stored a non-null one to it.
    public Dictionary<Slot, List<int>> ShownNonNull { get; } = [];
}
