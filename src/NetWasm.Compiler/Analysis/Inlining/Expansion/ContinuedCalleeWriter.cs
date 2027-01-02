// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

// Each of the callee's returns runs a copy of the caller's instructions after the call (InlinedCall.Continuation).
internal sealed class ContinuedCalleeWriter(ICalleeEntryWriter entries, ICalleeInstructionRewriter instructions) : ICalleeWriter
{
    private readonly ICalleeEntryWriter _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ICalleeInstructionRewriter _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));

    public void Write(InlinedCall call, InliningOutput output)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(call.Continuation);
        var locals = _entries.Write(call, output);
        var body = call.Plan.Body;
        var suffix = call.Continuation.Suffix;
        var offsets = Landings(call, output.Instructions.Count, suffix.Length);
        foreach (var instruction in body.Instructions)
        {
            if (call.LeavesOut(instruction)) continue;
            ImmutableArray<CilInstruction> written = instruction.Operation == CilOperation.Return
                ? suffix
                : [_instructions.Rewrite(instruction, call, locals, offsets)];
            foreach (var item in written) output.Add(item);
        }
    }

    // A return takes the length of the instructions copied to it.
    private static Dictionary<int, int> Landings(InlinedCall call, int first, int suffixLength)
    {
        var body = call.Plan.Body;
        var offsets = new Dictionary<int, int>(body.Instructions.Length + 1);
        var next = first;
        foreach (var instruction in body.Instructions)
        {
            offsets.Add(instruction.Offset, next);
            next += instruction.Operation == CilOperation.Return ? suffixLength : call.LeavesOut(instruction) ? 0 : 1;
        }
        offsets.Add(body.Instructions[^1].NextOffset, next);
        return offsets;
    }
}
