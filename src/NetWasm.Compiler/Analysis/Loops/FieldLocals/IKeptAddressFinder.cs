// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface IKeptAddressFinder
{
    // The instructions after which something may still reach the struct by an address the uses gave away, through the
    // calls it is passed to as well.
    ImmutableArray<int> Find(IEnumerable<StructFieldUse> uses);
}
