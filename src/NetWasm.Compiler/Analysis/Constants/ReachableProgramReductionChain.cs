// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Reductions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// One round of reductions; the caller rebuilds the program between rounds. The reductions that reach new code come
// first, and the first of them that changes anything ends the round, so the program has stopped growing before an
// optimization rewrites it on a fact that holds only for the whole program. Then every optimization runs against the
// same program and their changes share one round: each keeps what the program does, so a fact one derived from the
// program still holds after another's change, as long as that change reaches nothing the program did not. The first
// optimization's changes are taken whole, as a round's always were, and end the round if any of them makes a reference
// its old body did not make as often (a new callee, call site, field access or type test). A later optimization's change
// to a method is taken when no earlier one changed that method and it makes no such reference; otherwise it waits for a
// round that sees the rebuilt program. A large program needs fewer rebuilds this way.
// The optimizations run side by side once the growing reductions have changed nothing. Each reads the round's program,
// which nothing changes during the round, its own state and services the method analysis workers already share (the
// metadata resolvers, the type classifier, the analysis memo), and keeps its facts to itself; one
// that publishes what another one's analysis reads (the few-call-site inlining's choices, which the constant argument
// reduction's analyzer inlines) belongs among the growing reductions. Their changes are merged in their order, so the
// round takes what running them in turn takes. A growing reduction's change ends the round before any optimization runs, as
// before: an optimization's fact or renamed call must come from the program the round would have run it on.
internal sealed class ReachableProgramReductionChain(
    INewReferenceDetector newReferences,
    IEnumerable<IReachableProgramReducer> growing,
    IEnumerable<IReachableProgramReducer> optimizations) : IReachableProgramReducer
{
    private readonly INewReferenceDetector _newReferences = newReferences ?? throw new ArgumentNullException(nameof(newReferences));
    private readonly ImmutableArray<IReachableProgramReducer> _growing = Required(growing, nameof(growing));
    private readonly ImmutableArray<IReachableProgramReducer> _optimizations = Required(optimizations, nameof(optimizations));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        foreach (var reducer in _growing)
        {
            var changes = reducer.Reduce(program, roots);
            if (!changes.IsEmpty) return changes;
        }
        var proposals = OrderedParallel.MapEach(_optimizations.Length, index => _optimizations[index].Reduce(program, roots))
            .Where(static changes => !changes.IsEmpty).ToArray();
        if (proposals.Length == 0) return ImmutableDictionary<string, CilMethodBody>.Empty;
        if (proposals.Length == 1) return proposals[0];
        var originals = Originals(program, proposals.SelectMany(static changes => changes.Keys));
        var allocated = program.AllocatedTypes.ToHashSet();
        var first = proposals[0];
        if (!first.All(change => ReachesNothingNew(allocated, originals, change.Key, change.Value))) return first;
        var merged = first.ToBuilder();
        foreach (var proposal in proposals.Skip(1))
        {
            foreach (var (method, body) in proposal)
            {
                if (!merged.ContainsKey(method) && ReachesNothingNew(allocated, originals, method, body)) merged[method] = body;
            }
        }
        return merged.ToImmutable();
    }

    private static ImmutableArray<IReachableProgramReducer> Required(IEnumerable<IReachableProgramReducer> reducers, string name) =>
        reducers is null
            ? throw new ArgumentNullException(name)
            : [.. reducers.Select(reducer => reducer ?? throw new ArgumentException("A reducer is required.", name))];

    // The bodies the program holds for the methods the proposals rewrite, found in one pass over the program.
    private static Dictionary<string, CilMethodBody> Originals(ReachableProgram program, IEnumerable<string> methods)
    {
        var wanted = methods.ToHashSet(StringComparer.Ordinal);
        var originals = new Dictionary<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values))
        {
            if (wanted.Contains(method.Method.CanonicalName)) originals.TryAdd(method.Method.CanonicalName, method.Body);
        }
        return originals;
    }

    // A method the program does not hold has no body to compare with.
    private bool ReachesNothingNew(HashSet<CliTypeIdentity> allocated, Dictionary<string, CilMethodBody> originals, string method, CilMethodBody body) =>
        originals.TryGetValue(method, out var original) && !_newReferences.Detect(original, body, allocated);
}
