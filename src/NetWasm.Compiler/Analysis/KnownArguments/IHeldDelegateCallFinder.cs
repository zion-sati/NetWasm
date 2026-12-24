// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// An Invoke whose delegate's method is known: the index of the load that pushes the delegate, which the call alone reads,
// the call's index, and the call to make in its place.
internal sealed record HeldDelegateCall(int Load, int Call, KnownDelegateCall Direct);

internal interface IHeldDelegateCallFinder
{
    // The Invokes in the body that can call the method of the delegate a local holds.
    ImmutableArray<HeldDelegateCall> Find(CilMethodBody body);
}
