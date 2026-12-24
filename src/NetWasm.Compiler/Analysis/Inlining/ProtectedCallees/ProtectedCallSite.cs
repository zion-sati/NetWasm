// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;

// A call whose callee has exception regions: the types of the values the caller holds on the stack below the call's
// arguments, bottom first. A try block starts with an empty stack and a leave empties it, so they wait in locals.
internal sealed record ProtectedCallSite(ImmutableArray<CliTypeIdentity> Held)
{
    // The caller's instructions that pushed those values, where they are known.
    public ImmutableArray<CilInstruction> Producers { get; init; } = [];
}
