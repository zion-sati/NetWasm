// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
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
    IDelegatePassageReader delegates,
    IObjectUseInterruptionDetector interruptions,
    IObjectFreshnessProver freshness) : IObjectFusionPlanner
{
    private readonly IObjectLocalFinder _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IObjectCopyReader _copies = copies ?? throw new ArgumentNullException(nameof(copies));
    private readonly IObjectUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IObjectPassageReader _passages = passages ?? throw new ArgumentNullException(nameof(passages));
    private readonly IDelegatePassageReader _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    private readonly IObjectUseInterruptionDetector _interruptions = interruptions ?? throw new ArgumentNullException(nameof(interruptions));
    private readonly IObjectFreshnessProver _freshness = freshness ?? throw new ArgumentNullException(nameof(freshness));

    public ImmutableArray<ObjectCall> Plan(ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> allocations)
    {
        ArgumentNullException.ThrowIfNull(method);
        var instructions = method.Body.Instructions;
        var locals = _locals.Find(method, allocations);
        var stores = allocations.Select(static allocation => allocation.Index + 1).ToHashSet();
        var uses = ImmutableArray.CreateBuilder<ObjectUse>();
        var calls = ImmutableArray.CreateBuilder<ObjectCall>();
        foreach (var index in method.Accesses.Of(locals))
        {
            switch (instructions[index].Operation)
            {
                case CilOperation.LoadLocalAddress:
                // The locals hold these objects alone, and the freshness walk does not follow a handler's stores out.
                case CilOperation.StoreLocal when method.InHandler[index] || !stores.Contains(index) &&
                    !(_copies.Read(method, index) is { } source && locals.Contains(source)):
                    return default;
                case CilOperation.LoadLocal when _uses.Read(method, locals, index) is { } use:
                    uses.Add(use);
                    break;
                case CilOperation.LoadLocal:
                    if (_passages.Read(method, index, allocations[0].Type) is { } call)
                    {
                        calls.Add(call);
                        uses.Add(new(index, call.Call, ObjectUseKind.Read, null));
                        break;
                    }
                    if (_delegates.Read(method, index) is not { } held) return default;
                    calls.AddRange(held.Calls);
                    uses.Add(new(index, held.Creation, ObjectUseKind.Read, null));
                    break;
            }
        }
        var used = uses.ToImmutable();
        return _interruptions.Detect(allocations, used) || !_freshness.Proves(method, allocations, locals, used)
            ? default
            : calls.ToImmutable();
    }
}
