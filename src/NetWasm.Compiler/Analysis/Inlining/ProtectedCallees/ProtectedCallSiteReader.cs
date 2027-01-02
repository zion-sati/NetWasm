// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;

// A call in a filter stays a call, as a filter may hold no try block (ECMA-335 II.19). So does one that holds a value
// whose type is not known, which no local could be declared for, or a managed address, which would keep the caller's
// variable in memory for the whole method.
internal sealed class ProtectedCallSiteReader(IHeldValueTypeReader heldValues) : IProtectedCallSiteReader
{
    private readonly IHeldValueTypeReader _heldValues = heldValues ?? throw new ArgumentNullException(nameof(heldValues));

    public ProtectedCallSite? Read(InliningCaller caller, int call, ManagedInliningPlan plan)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(plan);
        var instruction = caller.Body.Instructions[call];
        if (caller.Body.ExceptionRegions.Any(region => InFilter(region, instruction.Offset)) ||
            !caller.Producers.Stacks.TryGetValue(instruction.Offset, out var stack))
        {
            return null;
        }
        var held = stack.Length - plan.Method.CallStackEffect(instruction.Operation).Pops;
        if (held == 0) return new([]);
        return _heldValues.Read(caller, call) is { } types &&
            types[..held] is var below &&
            below.All(static type => type is { Shape: not CliTypeShape.ManagedByReference })
                ? new([.. below.Select(static type => type!)]) { Producers = Producers(caller, call, held) }
                : null;
    }

    private static ImmutableArray<CilInstruction> Producers(InliningCaller caller, int call, int held) =>
        [.. Enumerable.Range(0, held).Select(slot => caller.Producers.Find(call, slot)).OfType<int>().Select(index => caller.Body.Instructions[index])];

    // A filter runs from its own offset to its handler's.
    private static bool InFilter(CilExceptionRegion region, int offset) =>
        region.FilterOffset is { } filter && offset >= filter && offset < region.HandlerOffset;
}
