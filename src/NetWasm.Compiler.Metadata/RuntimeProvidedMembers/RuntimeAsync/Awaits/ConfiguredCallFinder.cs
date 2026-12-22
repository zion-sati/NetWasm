// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.RuntimeAsyncAwaits;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// An await of a call's Task or ValueTask through ConfigureAwait with a constant, as Roslyn writes it:
// `call M; ldc.i4 b; callvirt Task.ConfigureAwait(bool); call Await(configured)`, with nothing branching to what follows the
// call. The call is taken directly, and what configured its task is dropped.
internal sealed class ConfiguredCallFinder : IConfiguredCallFinder
{
    public ConfiguredCall? Find(ImmutableArray<CilInstruction> instructions, int index, HashSet<int> targets, bool[] configuringLocals,
        IAwaitedCallFinder calls)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(configuringLocals);
        ArgumentNullException.ThrowIfNull(calls);
        if (index < 3) return null;
        var configure = instructions[index - 1];
        var constant = instructions[index - 2];
        if (targets.Contains(instructions[index].Offset) || targets.Contains(configure.Offset) ||
            targets.Contains(constant.Offset) ||
            configure is not
            {
                Operation: CilOperation.Call or CilOperation.CallVirtual,
                Operand: CilOperand.MethodInstance { Value: { Definition.Name: "ConfigureAwait" } method },
            } ||
            method.Signature.ParameterSignatureTypes is not [var parameter] || parameter.CanonicalName != "primitive:bool" ||
            constant is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 0 or 1 } flag })
        {
            return null;
        }
        switch (Shape(method.DeclaringType)?.Shape)
        {
            case ResultShape.Task or ResultShape.TaskOfResult:
                return calls.Find(instructions, index - 3, method.DeclaringType) is { } callOffset
                    ? new(callOffset, [constant.Offset, configure.Offset], flag.Value == 0, method.DeclaringType)
                    : null;
            // A ValueTask is a struct: Roslyn stores it in a local of its own to call ConfigureAwait on its address,
            // `call M; stloc v; ldloca v; ldc.i4 b; call ValueTask.ConfigureAwait(bool)`.
            case ResultShape.ValueTask or ResultShape.ValueTaskOfResult:
                if (index < 5) return null;
                var address = instructions[index - 3];
                var store = instructions[index - 4];
                return targets.Contains(address.Offset) || targets.Contains(store.Offset) ||
                    address is not { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } } ||
                    store is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } ||
                    stored != local || (uint)local >= (uint)configuringLocals.Length || !configuringLocals[local] ||
                    calls.Find(instructions, index - 5, method.DeclaringType) is not { } valueCallOffset
                    ? null
                    : new(valueCallOffset, [store.Offset, address.Offset, constant.Offset, configure.Offset], flag.Value == 0,
                        method.DeclaringType);
            default:
                return null;
        }
    }
}
