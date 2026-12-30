// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining.ReceiverGroups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Requests;

internal sealed class InliningRequestReader(
    InliningCaller caller,
    IJoinedLocalAddresses joined,
    ImmutableDictionary<int, LocalReceiverCalls> receiverLocals,
    IReceiverLocalReader receivers,
    ILoopConditionCallDecider loopConditions,
    ILocalAddressArgumentFinder localAddresses,
    bool nested,
    bool smallOnly,
    IReadOnlySet<int> planned) : IInliningRequestReader
{
    private readonly InliningCaller _caller = caller ?? throw new ArgumentNullException(nameof(caller));
    private readonly IJoinedLocalAddresses _joined = joined ?? throw new ArgumentNullException(nameof(joined));
    private readonly ImmutableDictionary<int, LocalReceiverCalls> _receiverLocals = receiverLocals ?? throw new ArgumentNullException(nameof(receiverLocals));
    private readonly IReceiverLocalReader _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly ILoopConditionCallDecider _loopConditions = loopConditions ?? throw new ArgumentNullException(nameof(loopConditions));
    private readonly ILocalAddressArgumentFinder _localAddresses = localAddresses ?? throw new ArgumentNullException(nameof(localAddresses));
    private readonly IReadOnlySet<int> _planned = planned ?? throw new ArgumentNullException(nameof(planned));
    private readonly ImmutableArray<(int Start, int End)> _loops = LoopSpans.Of(caller.Body);

    public ManagedInliningRequest? Read(int index)
    {
        var body = _caller.Body;
        var instruction = body.Instructions[index];
        // A constrained call passes its receiver by address. A call a runtime-async virtual request precedes stays the
        // call the request is for. One that no value of the program returns from stays too (CallStops).
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject) ||
            index > 0 && (body.Instructions[index - 1].Operation == CilOperation.Constrained ||
                RuntimeAsync.RuntimeAsyncVirtualRequest.Is(body.Instructions[index - 1])) ||
            CallStops.After(body, index) is { RuledOut: true })
        {
            return null;
        }
        return new(_caller.Method, instruction)
        {
            Planned = _planned.Contains(instruction.Offset),
            Nested = nested,
            SmallOnly = smallOnly,
            InLoop = LoopSpans.Contain(_loops, instruction.Offset),
            ConditionsLoop = _loopConditions.ConditionsLoop(body, _loops, index),
            LocalAddressArguments = instruction.Operand is CilOperand.MethodInstance { Value: var method }
                ? _localAddresses.Find(_caller.Producers, index, method, _joined)
                : [],
            ReceiverCalls = _receivers.Read(_caller.Producers, index) is { } local
                ? _receiverLocals.GetValueOrDefault(local)
                : null,
        };
    }
}
