// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReturnedArguments;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

internal interface IMovableStructLoadFinder
{
    // The loads of whole structs of few fields that push the same value anywhere before the call that takes it.
    ImmutableHashSet<int> Find(AddressedBody body);
}
