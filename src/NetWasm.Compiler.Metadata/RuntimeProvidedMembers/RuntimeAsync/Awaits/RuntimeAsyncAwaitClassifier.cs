// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// The awaits of a runtime-async method's CIL (RuntimeAsyncSourceReader's), each as the lowering takes it: of a statically
// bound call of a lowered method, which the caller calls directly; of a virtual or interface call, whose override may take it
// directly; or of an awaitable or awaiter, a leaf. RuntimeAsyncBodyBuilder lowers them, and the suspension facts read what
// each method awaits from the same classification. One pass over the instructions, after one each for the arrival offsets and
// the ConfigureAwait locals.
internal sealed class RuntimeAsyncAwaitClassifier : IRuntimeAsyncAwaitClassifier
{
    private readonly IArrivalOffsetFinder _arrivals;
    private readonly IConfiguringLocalFinder _configuringLocals;
    private readonly IConfiguredCallFinder _configured;
    private readonly IAwaitedCallFinder _directCalls;
    private readonly IAwaitedCallFinder _virtualCalls;
    private readonly IAwaitedCallFinder _tasks;

    public RuntimeAsyncAwaitClassifier(
        IArrivalOffsetFinder arrivals,
        IConfiguringLocalFinder configuringLocals,
        IConfiguredCallFinder configured,
        IAwaitedCallFinder directCalls,
        IAwaitedCallFinder virtualCalls,
        IAwaitedCallFinder tasks)
    {
        _arrivals = arrivals ?? throw new ArgumentNullException(nameof(arrivals));
        _configuringLocals = configuringLocals ?? throw new ArgumentNullException(nameof(configuringLocals));
        _configured = configured ?? throw new ArgumentNullException(nameof(configured));
        _directCalls = directCalls ?? throw new ArgumentNullException(nameof(directCalls));
        _virtualCalls = virtualCalls ?? throw new ArgumentNullException(nameof(virtualCalls));
        _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
    }

    public ImmutableArray<RuntimeAsyncAwait> Classify(CilMethodBody body, EntityKey helpers)
    {
        ArgumentNullException.ThrowIfNull(body);
        var awaits = ImmutableArray.CreateBuilder<RuntimeAsyncAwait>();
        var targets = _arrivals.Find(body);
        // The locals only ConfigureAwait patterns use: a ValueTask's goes through a local, which Roslyn reuses across
        // statements, so a fused pattern may drop its store only when nothing else reads the local.
        var configuringLocals = _configuringLocals.Find(body);
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            if (instruction is not { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var callee } } ||
                callee.Definition.DeclaringType != helpers)
            {
                continue;
            }
            var isAwaiter = callee.Definition.Name is "AwaitAwaiter" or "UnsafeAwaitAwaiter";
            var awaited = isAwaiter ? callee.MethodArguments[0] : callee.Signature.ParameterSignatureTypes[0];
            var configured = isAwaiter
                ? null
                : _configured.Find(body.Instructions, index, targets, configuringLocals, _directCalls);
            var direct = configured?.CallOffset ?? (isAwaiter || index == 0 || targets.Contains(instruction.Offset)
                ? null
                : _directCalls.Find(body.Instructions, index - 1, awaited));
            var configuredVirtual = isAwaiter || direct is not null
                ? null
                : _configured.Find(body.Instructions, index, targets, configuringLocals, _virtualCalls);
            var virtualCall = isAwaiter || direct is not null
                ? null
                : configuredVirtual?.CallOffset ?? (index == 0 || targets.Contains(instruction.Offset)
                    ? null
                    : _virtualCalls.Find(body.Instructions, index - 1, awaited));
            // Any other task or value task awaited through ConfigureAwait with a constant (a leaf await): the await
            // takes the task itself, as a direct call's await does, and drops what configured it. The configured
            // awaitable nests the task in two structs, which stay whole in memory where the task alone splits.
            var configuredLeaf = isAwaiter || direct is not null || virtualCall is not null
                ? null
                : _configured.Find(body.Instructions, index, targets, configuringLocals, _tasks);
            var fused = configured ?? configuredVirtual ?? configuredLeaf;
            awaits.Add(new(index, callee, awaited, isAwaiter, direct, virtualCall, fused?.Dropped ?? [],
                fused?.ContinuesAnywhere ?? false, fused?.Task));
        }
        return awaits.ToImmutable();
    }
}
