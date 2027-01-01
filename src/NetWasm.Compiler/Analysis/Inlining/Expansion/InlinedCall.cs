// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;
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

    // What the call holds on the stack, where the callee has exception regions; null where it has none.
    public ProtectedCallSite? Site { get; init; }

    // Where those values wait while the inlined body runs.
    public HeldValues Held { get; init; } = HeldValues.None;

    // What folding left empty in the callee is not copied: many rules look at the instruction next to a call or a store. A nop in a
    // callee with protected blocks is, as it may be all a block holds.
    public bool LeavesOut(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Nop && Plan.Body.ExceptionRegions.IsEmpty;

    // An instruction the inlined body needs that the callee does not have, at the call's source offset.
    public CilInstruction Synthesize(CilOperation operation, CilOperand operand) =>
        new(-1, -1, operation, operand) { OriginalOffset = Call.SourceOffset, SequencePointOffset = Call.SequencePointOffset };
}
