// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.FieldAccessors;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

// A callee that only reads or writes a field of the object it is called on finds the object, and the value, where the call
// does: on the stack. Its load or store takes the call's place and needs no local, so it goes however many the method has.
internal sealed class AccessorCallExpander(IFieldAccessorReader accessors, ICallExpander inner) : ICallExpander
{
    private readonly IFieldAccessorReader _accessors = accessors ?? throw new ArgumentNullException(nameof(accessors));
    private readonly ICallExpander _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public CallExpansion? Expand(InliningCaller caller, int call, ManagedInliningPlan plan, InliningOutput output)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(output);
        var instruction = caller.Body.Instructions[call];
        // A value's method is given its address, which the caller may hold as a local (ValueReceiverReader).
        if (instruction.Operation == CilOperation.NewObject || plan.Method.DeclaringType.IsValueType ||
            _accessors.Read(plan.Method, plan.Body) is not { } access)
        {
            return _inner.Expand(caller, call, plan, output);
        }
        output.Keep(instruction with
        {
            Operation = access.Operation,
            Operand = access.Operand,
            CallSite = CallSites.Inlined(instruction.CallSite, access.CallSite),
            InlinedFrom = InlineChain.Behind(access.InlinedFrom, InlineChain.Of(plan.Method, instruction.InlinedFrom)),
        });
        return new(call, null, 0);
    }
}
