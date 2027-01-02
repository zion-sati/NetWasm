// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;

// The caller's locals that keep the values a call holds on the stack while the inlined body runs: consecutive ones from
// the first, bottom of the stack first.
internal sealed record HeldValues(int FirstLocal, ImmutableArray<CliTypeIdentity> Types)
{
    public static HeldValues None { get; } = new(0, []);
}
