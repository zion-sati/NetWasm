// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// The local holds a delegate the method makes, or reads from the field C# caches it in. Every store that reaches the load
// must store a delegate over one method (KnownDelegateCallResolver). Invoke checks its delegate for null after its
// arguments are read and the load of a target would before, so the delegate must be proven not null.
internal sealed class HeldDelegateCallFinder(
    IInvokeCallFinder invokes,
    ICachedDelegateCreationView cachedDelegates,
    IKnownValueBodyAnalyzer locals,
    IKnownArgumentValueReader values,
    IKnownDelegateCallResolver delegateCalls,
    INonNullBodyFlow nonNull) : IHeldDelegateCallFinder
{
    private readonly IInvokeCallFinder _invokes = invokes ?? throw new ArgumentNullException(nameof(invokes));
    private readonly ICachedDelegateCreationView _cachedDelegates = cachedDelegates ?? throw new ArgumentNullException(nameof(cachedDelegates));
    private readonly IKnownValueBodyAnalyzer _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IKnownArgumentValueReader _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IKnownDelegateCallResolver _delegateCalls = delegateCalls ?? throw new ArgumentNullException(nameof(delegateCalls));
    private readonly INonNullBodyFlow _nonNull = nonNull ?? throw new ArgumentNullException(nameof(nonNull));

    public ImmutableArray<HeldDelegateCall> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.MethodInstance is not { } method || _invokes.Find(body) is not { IsEmpty: false } invokes) return [];

        // A value held passes between locals of its own type.
        var types = invokes.Select(static invoke => invoke.Method.DeclaringType).ToHashSet();
        var held = Enumerable.Range(0, body.LocalSignatureTypes.Length).Where(local => types.Contains(body.LocalSignatureTypes[local])).ToArray();
        if (held.Length == 0) return [];
        var analyzed = _locals.Analyze(_cachedDelegates.AsCreated(body), held);
        HashSet<int>? proven = null;
        var calls = ImmutableArray.CreateBuilder<HeldDelegateCall>();
        foreach (var invoke in invokes)
        {
            if (Receiver(analyzed, invoke) is { } load &&
                _values.Read(analyzed, load) is KnownDelegateObject value &&
                _delegateCalls.Resolve(value, invoke.Method) is { } direct &&
                (proven ??= [.. _nonNull.Solve(body, method).ProvenReceivers]).Contains(body.Instructions[invoke.Call].Offset))
            {
                calls.Add(new(load, invoke.Call, direct));
            }
        }
        return calls.ToImmutable();
    }

    // The load of the local the call takes its delegate from, when the call alone uses it: a check of the arguments that
    // throws drops it.
    private static int? Receiver(KnownValueBody body, InvokeCall invoke)
    {
        var offset = body.Body.Instructions[invoke.Call].Offset;
        return body.Validated.InstructionEntryStacks.TryGetValue(offset, out var stack) &&
            body.Origins.Producer(offset, stack.Length - invoke.Method.ArgumentCount) is { } producer &&
            body.Body.Instructions[producer].Operation == CilOperation.LoadLocal &&
            body.Origins.IsOnlyUsedBy(producer, invoke.Call)
                ? producer
                : null;
    }
}
