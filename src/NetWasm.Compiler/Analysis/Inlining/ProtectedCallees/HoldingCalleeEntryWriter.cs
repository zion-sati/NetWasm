// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;

// Once the arguments are off the stack, the values the caller holds below them go to their locals.
internal sealed class HoldingCalleeEntryWriter(ICalleeEntryWriter entries) : ICalleeEntryWriter
{
    private readonly ICalleeEntryWriter _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CalleeLocals Write(InlinedCall call, InliningOutput output)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(output);
        var start = output.Instructions.Count;
        var locals = _entries.Write(call, output);
        for (var value = call.Held.Types.Length - 1; value >= 0; value--)
        {
            output.Add(call.Synthesize(CilOperation.StoreLocal, new CilOperand.Index(call.Held.FirstLocal + value)));
        }
        // The caller may branch to the call, and a branch may not enter a try block from outside it.
        var body = call.Plan.Body;
        if (output.Instructions.Count == start && body.ExceptionRegions.Any(region => region.TryOffset == body.Instructions[0].Offset))
        {
            output.Add(call.Synthesize(CilOperation.Nop, new CilOperand.None()));
        }
        return locals;
    }
}
