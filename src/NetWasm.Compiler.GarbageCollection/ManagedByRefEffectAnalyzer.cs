// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection;

// Every body's effects at once, analyzed until none grows.
internal sealed class ManagedByRefEffectAnalyzer(
    IByRefArgumentFinder arguments,
    IByRefBodyAnalyzer bodyAnalyzer,
    IIndexedWorkExecutor work,
    int workerCount) : IManagedByRefEffectAnalyzer
{
    private readonly IByRefArgumentFinder _arguments = arguments ??
        throw new ArgumentNullException(nameof(arguments));
    private readonly IByRefBodyAnalyzer _bodyAnalyzer = bodyAnalyzer ??
        throw new ArgumentNullException(nameof(bodyAnalyzer));
    private readonly IIndexedWorkExecutor _work = work ??
        throw new ArgumentNullException(nameof(work));
    private readonly int _workerCount = workerCount >= 1
        ? workerCount
        : throw new ArgumentOutOfRangeException(nameof(workerCount));

    public ManagedByRefEffects Analyze(ManagedByRefEffectAnalysisRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Methods);
        ArgumentNullException.ThrowIfNull(request.ConstructedMethods);
        ArgumentNullException.ThrowIfNull(request.DispatchCallSites);

        var directIdentities = request.Methods.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Method.CanonicalName);
        var bodies = request.Methods
            .Select(pair => (Identity: directIdentities[pair.Key], pair.Value))
            .Concat(request.ConstructedMethods.Select(pair =>
                (Identity: pair.Key, pair.Value)))
            .ToDictionary(pair => pair.Identity, pair => pair.Value,
                StringComparer.Ordinal);
        var effects = bodies.Keys.ToDictionary(
            identity => identity,
            _ => ManagedByRefMethodEffects.Empty,
            StringComparer.Ordinal);

        // Every alias starts at an argument whose address the method takes or that is an
        // address itself, so a method with neither keeps empty effects. The others are
        // analyzed until their effects stop growing: first all of them, then only the
        // callers of those whose effects grew in the round before. A round reads the
        // effects as the last one left them, so its methods run in parallel. Effects only
        // grow with their callees', which reaches the same fixpoint as analyzing every
        // body in turn until none changes.
        // The analysis keeps no state of its own, so each worker is the one body analyzer. Each body's candidate arguments are
        // found on all cores too: one at a time they took 1.3 s of the issue-253 SampleApp's program builds on the i7.
        var workers = Enumerable.Repeat(_bodyAnalyzer, _workerCount).ToArray();
        var listed = bodies.ToArray();
        var candidates = _work.Execute(workers, listed.Length, (_, index) => _arguments.Find(listed[index].Value));
        var methods = Enumerable.Range(0, listed.Length)
            .Where(index => !candidates[index].IsEmpty)
            .Select(index => new AnalyzedMethod(listed[index].Key, listed[index].Value, candidates[index]))
            .ToArray();
        var identities = bodies.Keys.ToHashSet(StringComparer.Ordinal);
        Dictionary<string, List<int>>? callers = null;
        var calleesByMethod = ImmutableDictionary.CreateBuilder<string, ImmutableArray<string>>(StringComparer.Ordinal);
        var round = Enumerable.Range(0, methods.Length).ToArray();
        // Each round reads the effects as the rounds before it left them.
        var known = Lookups.Of(effects);
        while (round.Length != 0)
        {
            var results = _work.Execute(workers, round.Length, (analyzer, index) =>
            {
                var method = methods[round[index]];
                return analyzer.Analyze(new(
                    method.Identity,
                    method.Body,
                    method.Candidates,
                    known,
                    identities,
                    directIdentities,
                    request.DispatchCallSites));
            });
            if (callers is null)
            {
                callers = new(StringComparer.Ordinal);
                for (var index = 0; index < results.Length; index++)
                {
                    calleesByMethod[methods[round[index]].Identity] = [.. results[index].Callees.Order(StringComparer.Ordinal)];
                    foreach (var callee in results[index].Callees)
                    {
                        if (!callers.TryGetValue(callee, out var calling))
                        {
                            callers.Add(callee, calling = []);
                        }
                        calling.Add(round[index]);
                    }
                }
            }

            var next = new SortedSet<int>();
            for (var index = 0; index < results.Length; index++)
            {
                var identity = methods[round[index]].Identity;
                var combined = effects[identity].Union(results[index].Effects);
                if (combined != effects[identity])
                {
                    effects[identity] = combined;
                    if (callers.TryGetValue(identity, out var calling))
                    {
                        next.UnionWith(calling);
                    }
                }
            }
            round = [.. next];
        }

        return new(effects.ToImmutableDictionary(StringComparer.Ordinal))
        {
            Callees = calleesByMethod.ToImmutable(),
        };
    }

    private sealed record AnalyzedMethod(
        string Identity,
        ManagedMethodBody Body,
        ImmutableHashSet<int> Candidates);
}
