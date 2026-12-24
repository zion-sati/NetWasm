// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Inlining.Initialization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal sealed class CalleeEntryWriter(IUnassignedLocalFinder unassignedLocals, ILocalZeroingWriter zeroing) : ICalleeEntryWriter
{
    private readonly IUnassignedLocalFinder _unassignedLocals = unassignedLocals ?? throw new ArgumentNullException(nameof(unassignedLocals));
    private readonly ILocalZeroingWriter _zeroing = zeroing ?? throw new ArgumentNullException(nameof(zeroing));

    public CalleeLocals Write(InlinedCall call, InliningOutput output)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(output);
        var plan = call.Plan;
        var locals = AddLocals(plan, output);
        StoreArguments(call, locals.ArgumentStart, output);
        if (call.Instance is { Local: var created })
        {
            // newobj zeroes the value before its constructor runs.
            output.Add(call.Synthesize(CilOperation.LoadLocalAddress, new CilOperand.Index(created)));
            output.Add(call.Synthesize(CilOperation.InitializeObject, new CilOperand.TypeIdentity(plan.Method.DeclaringType)));
        }
        // The callee's locals that it may read before writing start zero, as they would where it is entered.
        foreach (var (operation, operand) in _zeroing.Zero(plan.Body, _unassignedLocals.Find(plan.Body), locals.LocalStart))
        {
            output.Add(call.Synthesize(operation, operand));
        }
        return locals;
    }

    private static CalleeLocals AddLocals(ManagedInliningPlan plan, InliningOutput output)
    {
        var argumentStart = output.Locals.Count;
        foreach (var argument in plan.Method.GetArgumentTypes())
        {
            output.Locals.Add(argument.StackKind);
            output.LocalTypes.Add(argument);
        }
        var localStart = output.Locals.Count;
        output.Locals.AddRange(plan.Body.Locals);
        output.LocalTypes.AddRange(plan.Body.LocalSignatureTypes);
        output.Pinned.UnionWith(plan.Body.PinnedLocals.Select(local => local + localStart));
        return new(argumentStart, localStart);
    }

    // The last argument is on top of the stack.
    private static void StoreArguments(InlinedCall call, int argumentStart, InliningOutput output)
    {
        for (var argument = call.Plan.Method.GetArgumentTypes().Length - 1;
             argument >= (call.Receiver is null ? 0 : 1);
             argument--)
        {
            if (call.Forwarded.ContainsKey(argument)) continue;
            output.Add(call.Synthesize(CilOperation.StoreLocal, new CilOperand.Index(argumentStart + argument)));
        }
    }
}
