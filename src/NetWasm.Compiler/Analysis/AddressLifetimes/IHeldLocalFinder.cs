// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal interface IHeldLocalFinder
{
    // Those of the locals whose address the body puts where something may still reach the local by it: in a variable, a ref
    // struct or a pointer, or in a constructor's hands. One that only calls take, which are done with it when they return,
    // is not held.
    ImmutableHashSet<int> Find(CilMethodBody body, IEnumerable<int> locals);
}
