// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// An instance call's object, held in a slot or a row: a callvirt checks its object as a field access does, and a direct
// call, which checks nothing, takes an object an earlier access checked as proven, which the receiver prover reads.
internal sealed class CallReceiverRecorder(ICalledMethodResolver calledMethods) : IArrayAccessRecorder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));

    public ImmutableArray<CilOperation> Operations { get; } = [CilOperation.Call, CilOperation.CallVirtual];

    public void Record(ArrayAccessSite site, ArrayAccessFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var (block, instruction, stack, origins) = site;
        // How deep beneath the top of the stack an instance call's object lies.
        if (_calledMethods.Resolve(instruction) is not { Definition.IsStatic: false } callee)
        {
            return;
        }
        var depth = callee.Signature.ParameterTypes.Length + 1;
        if (stack.Length >= depth && stack[^depth] == CliValueKind.ManagedReference && origins[^depth].Slot is { } target &&
            !facts.Exposed.Contains(target))
        {
            if (instruction.Operation == CilOperation.CallVirtual)
            {
                facts.Dereference(target, instruction.Offset, block);
                facts.CheckedReferences.Add(target);
            }
            else if (facts.CheckedReferences.Contains(target))
            {
                facts.NonNull.Add(instruction.Offset);
            }
            else if (facts.Stable.Contains(target))
            {
                // Proven where an access dominates it; the call itself proves nothing later.
                facts.Unproven.Add((block, instruction.Offset, target));
            }
        }
        else if (stack.Length >= depth && stack[^depth] == CliValueKind.ManagedReference &&
            origins[^depth].Of is { } targetRow && !targetRow.Exposed(facts.Exposed))
        {
            // Proven by an earlier check of the row. The call proves nothing after itself: it may store any reference
            // in the row's element, so its effect forgets every row.
            if (facts.CheckedRows.Contains(targetRow)) facts.NonNull.Add(instruction.Offset);
        }
    }
}
