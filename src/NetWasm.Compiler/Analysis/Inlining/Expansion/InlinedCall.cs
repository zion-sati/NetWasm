// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

// A call to replace by its callee's body, and where the body finds what the call passed it.
internal sealed record InlinedCall(CilInstruction Call, ManagedInliningPlan Plan)
{
    // The address the body reads argument 0 as, repeated at each read; null when argument 0 is spilled.
    public CilInstruction? Receiver { get; init; }

    // The loads the body repeats in place of its arguments, by argument.
    public required IReadOnlyDictionary<int, CilInstruction> Forwarded { get; init; }

    // Where the value newobj constructs is built; null for a call.
    public ConstructedInstance? Instance { get; init; }

    // A try region starts right after the call.
    public bool TryFollows { get; init; }

    // The caller's instructions after the call, copied to each of the callee's returns; null when the returns branch to
    // the code after the call.
    public TerminalContinuationInliningPlan? Continuation { get; init; }

    // An instruction the inlined body needs that the callee does not have, at the call's source offset.
    public CilInstruction Synthesize(CilOperation operation, CilOperand operand) =>
        new(-1, -1, operation, operand) { OriginalOffset = Call.SourceOffset };
}
