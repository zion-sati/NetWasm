// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A body, and the offsets of the calls of interest in it.
internal sealed record CheckedCalls(CilMethodBody Body, ImmutableHashSet<int> Calls);

internal interface IReceiverCheckWriter
{
    // The body with the null check of each callvirt among the calls written out before it, and the calls where they are now.
    CheckedCalls Write(CilMethodBody body, ImmutableHashSet<int> calls);
}
