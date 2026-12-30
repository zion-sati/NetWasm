// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A callvirt of a method that no class overrides, as it is not virtual or is final, on a receiver the flow across blocks proves is not null, is a call: the
// callvirt only checked the receiver. A callee whose body does not touch its receiver first then inlines too, as a
// list's GetEnumerator, which passes it to the enumerator's constructor.
internal sealed class NonNullReceiverCallRewriter(INonNullBodyFlow flow, ICalledMethodResolver calledMethods) : IMethodRewriteRule
{
    private readonly INonNullBodyFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.MethodInstance is not { } method || !body.Instructions.Any(ChecksItsReceiver)) return body;
        var proven = _flow.Solve(body, method).ProvenReceivers.ToHashSet();
        return body.Instructions.Any(Proven)
            ? body with
            {
                Instructions = [.. body.Instructions.Select(instruction =>
                    Proven(instruction) ? instruction with { Operation = CilOperation.Call } : instruction)],
            }
            : body;

        bool Proven(CilInstruction instruction) => proven.Contains(instruction.Offset) && ChecksItsReceiver(instruction);
    }

    private bool ChecksItsReceiver(CilInstruction instruction) =>
        instruction.Operation == CilOperation.CallVirtual &&
        _calledMethods.Resolve(instruction) is { Definition: { HasManagedBody: true } method } &&
        (!method.IsVirtual || method.IsFinal);
}
