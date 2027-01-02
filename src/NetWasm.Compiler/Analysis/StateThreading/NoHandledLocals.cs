// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Leaves out no local because a handler uses it: the threader then keeps the stores such a local's handlers read.
internal sealed class NoHandledLocals : IHandledLocalFinder
{
    public ImmutableHashSet<int> Find(CilMethodBody body) => [];
}
