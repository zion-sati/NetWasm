// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Inlining;

// The calls whose receiver is one local's address, every address the body takes of it, with the methods they call.
// Whether inlining frees the local depends on all of them, so it is weighed once for the group.
internal sealed class LocalReceiverCalls(ImmutableArray<LocalReceiverCall> calls)
{
    public ImmutableArray<LocalReceiverCall> Calls { get; } = calls;

    public bool AnyInLoop { get; } = calls.Any(static call => call.InLoop);

    // Whether every call's callee is one the resolver takes for the group, once weighed.
    public bool? Inlinable { get; set; }
}
