// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Forwarding;

internal sealed class ValueReceiverReader(IArgumentWriteDecider argumentWrites) : IValueReceiverReader
{
    private readonly IArgumentWriteDecider _argumentWrites = argumentWrites ?? throw new ArgumentNullException(nameof(argumentWrites));

    public ValueReceiver? Read(InliningCaller caller, int call, ManagedInliningPlan plan)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(plan);
        var instructions = caller.Body.Instructions;
        var depth = caller.Producers.Stacks.TryGetValue(instructions[call].Offset, out var stack)
            ? stack.Length - plan.Method.GetArgumentTypes().Length
            : -1;
        if (depth < 0 || stack[depth] != CliValueKind.ManagedAddress)
        {
            return null;
        }
        // A local's or argument's address never changes, so the body reads it directly instead of through a spilled copy,
        // and the instance stays a plain local.
        return new(caller.Producers.Find(call, depth) is { } producer &&
            instructions[producer].Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress &&
            !_argumentWrites.IsWritten(plan.Body, 0)
            ? instructions[producer]
            : null);
    }
}
