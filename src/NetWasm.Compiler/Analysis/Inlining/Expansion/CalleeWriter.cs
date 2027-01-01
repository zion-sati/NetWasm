// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

// The callee's returns branch to the code after the call.
internal sealed class CalleeWriter(
    ICalleeEntryWriter entries, ICalleeInstructionRewriter instructions, ICalleeRegionImporter regions) : ICalleeWriter
{
    private readonly ICalleeEntryWriter _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ICalleeInstructionRewriter _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
    private readonly ICalleeRegionImporter _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public void Write(InlinedCall call, InliningOutput output)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(output);
        var locals = _entries.Write(call, output);
        var body = call.Plan.Body;
        var offsets = Landings(call, output.Instructions.Count);
        var end = offsets[body.Instructions[^1].NextOffset];
        _regions.Import(body.ExceptionRegions, locals, offsets, output);
        foreach (var instruction in body.Instructions[..^1])
        {
            if (call.LeavesOut(instruction)) continue;
            output.Add(instruction.Operation == CilOperation.Return
                ? call.Synthesize(CilOperation.Branch, new CilOperand.BranchTarget(end))
                : _instructions.Rewrite(instruction, call, locals, offsets));
        }
        // A branch may not enter a try region from outside it, so the callee's returns branch to a nop before a try that
        // starts after the call.
        if (call.TryFollows)
        {
            output.Add(call.Synthesize(CilOperation.Nop, new CilOperand.None()));
        }
        if (call.Instance is { Store: null, Local: var value })
        {
            output.Add(call.Synthesize(CilOperation.LoadLocal, new CilOperand.Index(value)));
        }
    }

    // The final return lands on the code after the call, and what is not copied on the instruction after it.
    private static Dictionary<int, int> Landings(InlinedCall call, int first)
    {
        var body = call.Plan.Body;
        var offsets = new Dictionary<int, int>(body.Instructions.Length + 1);
        var next = first;
        foreach (var instruction in body.Instructions[..^1])
        {
            offsets.Add(instruction.Offset, next);
            if (!call.LeavesOut(instruction)) next++;
        }
        var terminal = body.Instructions[^1];
        offsets.Add(terminal.Offset, next);
        offsets.Add(terminal.NextOffset, next);
        return offsets;
    }
}
