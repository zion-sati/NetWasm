// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// One use that would keep the object refuses it whole: inlining only some of its calls grows the code and still
// allocates. The calls join the other uses in the proof that each load sees the newest object, as replacing it takes, so
// the object at each call is known and never null.
internal sealed class ObjectFusionPlanner(
    IObjectLocalFinder locals,
    IObjectCopyReader copies,
    IObjectUseReader uses,
    IObjectPassageReader passages,
    IObjectUseInterruptionDetector interruptions,
    IObjectFreshnessProver freshness) : IObjectFusionPlanner
{
    private readonly IObjectLocalFinder _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IObjectCopyReader _copies = copies ?? throw new ArgumentNullException(nameof(copies));
    private readonly IObjectUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IObjectPassageReader _passages = passages ?? throw new ArgumentNullException(nameof(passages));
    private readonly IObjectUseInterruptionDetector _interruptions = interruptions ?? throw new ArgumentNullException(nameof(interruptions));
    private readonly IObjectFreshnessProver _freshness = freshness ?? throw new ArgumentNullException(nameof(freshness));

    public ImmutableArray<ObjectCall> Plan(ObjectReplacementMethod method, ReplaceableAllocation allocation)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(allocation);
        var instructions = method.Body.Instructions;
        var locals = _locals.Find(method, [allocation]);
        var uses = ImmutableArray.CreateBuilder<ObjectUse>();
        var calls = ImmutableArray.CreateBuilder<ObjectCall>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operand is not CilOperand.Index { Value: var local } || !locals.Contains(local)) continue;
            switch (instructions[index].Operation)
            {
                case CilOperation.LoadLocalAddress:
                // The locals hold this object alone, and the freshness walk does not follow a handler's stores out.
                case CilOperation.StoreLocal when method.InHandler[index] || index != allocation.Index + 1 &&
                    !(_copies.Read(method, index) is { } source && locals.Contains(source)):
                    return default;
                case CilOperation.LoadLocal when _uses.Read(method, locals, index) is { } use:
                    uses.Add(use);
                    break;
                case CilOperation.LoadLocal:
                    if (_passages.Read(method, index, allocation.Type) is not { } call) return default;
                    calls.Add(call);
                    uses.Add(new(index, call.Call, ObjectUseKind.Read, null));
                    break;
            }
        }
        var used = uses.ToImmutable();
        return _interruptions.Detect([allocation], used) || !_freshness.Proves(method, [allocation], locals, used)
            ? default
            : calls.ToImmutable();
    }
}
