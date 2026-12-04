// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The methods no return of which is null, so a call to one passes on a reference that is not null: a factory that
// returns what it makes (`=> new X(...)`, either arm of `c ? new X() : new Y()`), a getter that caches one
// (`_field ??= Create()`), and a virtual getter every override of which makes one. Each body that runs
// (BodiesThatRun) and returns a reference is read once: what its rets return (NonNullValueFlow) names the methods it
// needs to return no null itself, or it may return null.
// A method stays while every method it needs does: the greatest such set, since a call that returns has a finite call
// tree, and the deepest call in it returns what needs nothing further. Removing a method removes those needing it, once
// each, so the work is linear in the bodies and the calls they need.
internal sealed class NonNullReturnFinder(INonNullValueFlow flow, IRuntimeIntrinsicRegistry intrinsics, IProgramFactQueries queries)
    : INonNullReturnFinder
{
    private readonly INonNullValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IProgramFactQueries _queries = queries ?? throw new ArgumentNullException(nameof(queries));

    public NonNullCalls Find(IReadOnlyList<ManagedMethodBody> bodies, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        ArgumentNullException.ThrowIfNull(sites);
        // Reading a body reads only the body, so the bodies are read on all cores.
        var needs = OrderedParallel.Map(bodies.Count, position => Needs(bodies[position], sites));
        var candidates = new HashSet<string>(StringComparer.Ordinal);
        for (var position = 0; position < bodies.Count; position++)
        {
            if (needs[position] is not null) candidates.Add(bodies[position].Method.CanonicalName);
        }
        var kept = new HashSet<string>(candidates, StringComparer.Ordinal);
        var needing = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var removed = new Queue<string>();
        for (var position = 0; position < bodies.Count; position++)
        {
            if (needs[position] is not { } needed) continue;
            var name = bodies[position].Method.CanonicalName;
            foreach (var method in needed)
            {
                if (!candidates.Contains(method))
                {
                    if (kept.Remove(name)) removed.Enqueue(name);
                    continue;
                }
                if (!needing.TryGetValue(method, out var list)) needing[method] = list = [];
                list.Add(name);
            }
        }
        while (removed.TryDequeue(out var method))
        {
            if (!needing.TryGetValue(method, out var list)) continue;
            foreach (var name in list)
            {
                if (kept.Remove(name)) removed.Enqueue(name);
            }
        }
        return new NonNullCalls(kept, sites);
    }

    // The methods a body needs to return no null, or null when it is no candidate: it returns no reference, its body is
    // not what runs, or a return may be null whatever its callees return.
    private ImmutableHashSet<string>? Needs(ManagedMethodBody method, IReadOnlyDictionary<string, DispatchCallSiteModel> sites) =>
        method.Method.Signature.ReturnType == CliValueKind.ManagedReference && BodiesThatRun.Runs(method.Method.Definition, _intrinsics, _queries)
            ? _flow.Solve(method, sites).Returns
            : null;
}
