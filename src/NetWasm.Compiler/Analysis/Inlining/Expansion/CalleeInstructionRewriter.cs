// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal sealed class CalleeInstructionRewriter(
    ICalleeAccessRewriter accesses,
    IBranchTargetRemapper branches) : ICalleeInstructionRewriter
{
    private readonly ICalleeAccessRewriter _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IBranchTargetRemapper _branches = branches ?? throw new ArgumentNullException(nameof(branches));

    public CilInstruction Rewrite(
        CilInstruction instruction, InlinedCall call, CalleeLocals locals, IReadOnlyDictionary<int, int> offsets)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(call);
        var rewritten = _accesses.Rewrite(instruction, call, locals);
        return rewritten with
        {
            Operand = _branches.Remap(rewritten.Operand, offsets),
            CallSite = CallSites.Inlined(call.Call.CallSite, rewritten.CallSite),
            InlinedFrom = InlineChain.Behind(
                instruction.InlinedFrom, new InlineChain(call.Plan.Method.CanonicalName, call.Call.InlinedFrom)),
        };
    }
}
