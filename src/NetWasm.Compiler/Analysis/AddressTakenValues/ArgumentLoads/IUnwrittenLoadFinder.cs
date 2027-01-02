// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReturnedArguments;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

internal interface IUnwrittenLoadFinder
{
    // The loads of a local or argument that nothing writes while the value they pushed is on the stack.
    ImmutableHashSet<int> Find(AddressedBody body);
}
