// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;

// Writes a callee that has exception regions: the values the caller holds on the stack wait in locals while it runs, and
// return to the stack after it, below its result.
internal sealed class ProtectedCalleeWriter(ICalleeWriter callees) : ICalleeWriter
{
    private readonly ICalleeWriter _callees = callees ?? throw new ArgumentNullException(nameof(callees));

    public void Write(InlinedCall call, InliningOutput output)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(call.Site);
        var held = call.Site.Held;
        if (held.IsEmpty)
        {
            _callees.Write(call, output);
            return;
        }
        var first = output.Locals.Count;
        foreach (var type in held) output.AddLocal(type);
        foreach (var producer in call.Site.Producers) output.Hold(producer);
        _callees.Write(call with { Held = new(first, held) }, output);
        int? result = Result(call) is { } left ? output.AddLocal(left) : null;
        if (result is { } stored) output.Add(call.Synthesize(CilOperation.StoreLocal, new CilOperand.Index(stored)));
        for (var value = 0; value < held.Length; value++)
        {
            output.Add(call.Synthesize(CilOperation.LoadLocal, new CilOperand.Index(first + value)));
        }
        if (result is { } loaded) output.Add(call.Synthesize(CilOperation.LoadLocal, new CilOperand.Index(loaded)));
    }

    // The type of the value the call leaves on the stack; null where it leaves none.
    private static CliTypeIdentity? Result(InlinedCall call) => call switch
    {
        { Instance.Store: not null } => null,
        { Instance: not null } => call.Plan.Method.DeclaringType,
        _ when call.Plan.Method.Signature.ReturnType == CliValueKind.Void => null,
        _ => call.Plan.Method.Signature.ReturnSignatureType,
    };
}
