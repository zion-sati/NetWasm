// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ArrayStores;

namespace NetWasm.Compiler.Analysis.ArrayStores;

internal interface IArrayStoreTestPlanner
{
    // For each type of array the program makes, what it holds, where that is more than objects of exactly its element type
    // and less than every object.
    ImmutableArray<ArrayStoreTest> Plan(IEnumerable<CliTypeIdentity> allocatedTypes);
}
