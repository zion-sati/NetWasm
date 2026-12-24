// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DeadValues;

internal interface IEffectFreeMethodFinder
{
    // The methods (by canonical name) a call of which does nothing a later instruction could see but return.
    ImmutableHashSet<string> Find(IReadOnlyList<ManagedMethodBody> bodies);
}

// Each body is read once (EffectFreeBodyReader) for the callees it needs. A method is effect-free once every method it
// needs is: the least such set, built from the methods that need nothing, as a call that never returns (a method that
// calls itself forever, or methods that call each other) overflows the stack, which is an effect. A method in a cycle of
// calls therefore never joins, nor does any method that needs one outside the bodies given (an extern, an intrinsic).
// Each method is taken once and each need followed once, so the work is linear in the bodies and their calls.
internal sealed class EffectFreeMethodFinder(IEffectFreeBodyReader reader) : IEffectFreeMethodFinder
{
    private readonly IEffectFreeBodyReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));

    public ImmutableHashSet<string> Find(IReadOnlyList<ManagedMethodBody> bodies)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        // Reading a body reads only the body, so the bodies are read on all cores.
        var needs = OrderedParallel.Map(bodies.Count, position => _reader.Read(bodies[position]));
        var pending = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var position = 0; position < bodies.Count; position++)
        {
            if (needs[position] is { } needed) pending.Add(bodies[position].Method.CanonicalName, needed.Count);
        }
        var needing = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var ready = new Queue<string>();
        for (var position = 0; position < bodies.Count; position++)
        {
            if (needs[position] is not { } needed) continue;
            var name = bodies[position].Method.CanonicalName;
            if (needed.IsEmpty) ready.Enqueue(name);
            foreach (var callee in needed)
            {
                if (!pending.ContainsKey(callee)) continue;
                if (!needing.TryGetValue(callee, out var list)) needing[callee] = list = [];
                list.Add(name);
            }
        }
        var free = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        while (ready.TryDequeue(out var method))
        {
            free.Add(method);
            if (!needing.TryGetValue(method, out var list)) continue;
            foreach (var caller in list)
            {
                if (--pending[caller] == 0) ready.Enqueue(caller);
            }
        }
        return free.ToImmutable();
    }
}
