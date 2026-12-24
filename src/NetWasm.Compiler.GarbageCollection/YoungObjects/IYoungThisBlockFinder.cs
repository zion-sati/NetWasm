// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

internal interface IYoungThisBlockFinder
{
    // For a constructor whose this is young when it starts, whether each block, by index, starts with it still young;
    // null for any other method, and for one that stores to this or takes its address.
    bool[]? Find(ManagedMethodBody method, IReadOnlyDictionary<int, SafepointRootMap> safepoints);
}
