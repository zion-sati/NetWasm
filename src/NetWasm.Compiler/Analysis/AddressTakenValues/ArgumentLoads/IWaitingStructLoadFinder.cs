// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReturnedArguments;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

internal interface IWaitingStructLoadFinder
{
    // The loads of whole structs that a call or a store takes and that can go to just before it, in the order they have there.
    ImmutableArray<MovedLoad> Find(AddressedBody body);
}
