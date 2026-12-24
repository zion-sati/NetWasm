// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

// What a block's later blocks start from: what it leaves on the stack, the addresses its accesses had reached by its
// end, and the values its slots held.
internal sealed record ByRefBlockExit(IReadOnlyList<AddressOrigin> Stack, AddressWitnesses Witnesses, StoredValues Values);

// What a block has learned so far: its stack, what it last stored to each slot, the slots it dereferenced since, and
// the addresses its accesses reached.
internal sealed class ByRefBlockState(IEnumerable<AddressOrigin> stack, AddressWitnesses witnesses, StoredValues values)
{
    public List<AddressOrigin> Stack { get; } = [.. stack];
    public Dictionary<Slot, AddressOrigin> Stored { get; } = [];
    public HashSet<Slot> Dereferenced { get; } = [];
    public AddressWitnesses Witnesses { get; set; } = witnesses;
    public StoredValues Values { get; set; } = values;
}
