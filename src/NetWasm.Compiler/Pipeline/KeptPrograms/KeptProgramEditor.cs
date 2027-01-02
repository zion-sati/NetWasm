// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>
/// The edited methods add what they added before, but for their strings, so what they leave to change is what the program keeps
/// by method: their bodies, what their calls and type tests meet, their by-ref effects and what they add.
/// </summary>
internal sealed class KeptProgramEditor(IKeptStringPlanner strings) : IKeptProgramEditor
{
    private readonly IKeptStringPlanner _strings = strings ?? throw new ArgumentNullException(nameof(strings));

    public CutoffFinding<ReachableProgram> Edit(ReachableProgram program, EditedMethodFacts edited,
        IReadOnlyDictionary<string, MethodContributionRecord> contributions)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(contributions);
        var analyzed = edited.Analyzed;
        if (!_strings.Plan(program, analyzed).Holds(out var literals, out var undecided)) return CutoffFinding<ReachableProgram>.Blocked(undecided);
        var bodies = analyzed.Methods.ToDictionary(static method => method.Method.CanonicalName, static method => method.Body, StringComparer.Ordinal);
        if (!Dispatches(program, edited, bodies).Holds(out var dispatches, out var uncalled)) return CutoffFinding<ReachableProgram>.Blocked(uncalled);
        // The next compile finds an edited method's calls where they are now.
        var calls = analyzed.Sites.DispatchCallSites.Values.GroupBy(static site => site.Caller, StringComparer.Ordinal).ToDictionary(static sites => sites.Key,
            static sites => sites.OrderBy(static site => site.IlOffset).Select(static site => new FlowSiteRecord(site.IlOffset, site.Declaration.CanonicalName))
                .ToImmutableArray(), StringComparer.Ordinal);
        return program with
        {
            StringLiterals = literals,
            Methods = Replaced(program.Methods, bodies),
            ConstructedMethods = Replaced(program.ConstructedMethods, bodies),
            DispatchCallSites = dispatches,
            ReducedMethods = program.ReducedMethods.Except(bodies.Keys).Union(analyzed.Reduced),
            TypeTestSites = program.TypeTestSites.Where(site => !bodies.ContainsKey(site.Value.Caller)).Concat(analyzed.Sites.TypeTestSites)
                .ToImmutableDictionary(StringComparer.Ordinal),
            // The other methods' are there once their bodies are read.
            ManagedCallSites = new ExtendedDictionary<ManagedCallSiteKey, ManagedCallSite>(program.ManagedCallSites, analyzed.Methods.SelectMany(static method => method.Instructions.CallSites).ToImmutableDictionary(static site => site.Key)),
            ManagedByRefEffects = program.ManagedByRefEffects with
            {
                Methods = program.ManagedByRefEffects.Methods.ToImmutableDictionary(StringComparer.Ordinal).SetItems(edited.ByRefEffects.ByMethod),
            },
            MethodContributions = contributions.ToDictionary(static pair => pair.Key, pair => new MethodContribution(
                    new(new(pair.Value.Assembly), pair.Value.Token), analyzed.Contributions.GetValueOrDefault(pair.Key, pair.Value.Fingerprint))
            { FlowSites = bodies.ContainsKey(pair.Key) ? calls.GetValueOrDefault(pair.Key, []) : pair.Value.FlowSites }, StringComparer.Ordinal),
        };
    }

    // An edited method keeps its place, and so the program its order.
    private static ProgramDictionary<TKey, ManagedMethodBody> Replaced<TKey>(ProgramDictionary<TKey, ManagedMethodBody> methods,
        Dictionary<string, ManagedMethodBody> edited) where TKey : notnull =>
        methods.Select(pair => edited.TryGetValue(pair.Value.Method.CanonicalName, out var body) ? KeyValuePair.Create(pair.Key, body) : pair)
            .ToProgramDictionary(methods.Comparer);

    // A call dispatched by receiver flow takes the kept program's site, whose targets the flow found, at the call's offset now.
    private static CutoffFinding<ProgramDictionary<string, DispatchCallSiteModel>> Dispatches(ReachableProgram program, EditedMethodFacts edited,
        Dictionary<string, ManagedMethodBody> bodies)
    {
        var now = edited.Analyzed.Sites.DispatchCallSites.ToDictionary(StringComparer.Ordinal);
        foreach (var (planned, kept) in edited.FlowCalls.Calls)
        {
            if (!program.DispatchCallSites.TryGetValue(kept, out var site))
                return CutoffFinding<ProgramDictionary<string, DispatchCallSiteModel>>.Blocked($"the last compile has no call at {kept}");
            now[planned.Key] = site with { IlOffset = planned.IlOffset };
        }
        // An edited method's calls take the place of those it had, in their order.
        var calls = now.Values.OrderBy(static site => site.IlOffset).ToLookup(static site => site.Caller, StringComparer.Ordinal);
        var sites = new Dictionary<string, DispatchCallSiteModel>(program.DispatchCallSites.Count, StringComparer.Ordinal);
        foreach (var (key, site) in program.DispatchCallSites)
        {
            if (!bodies.ContainsKey(site.Caller)) sites.Add(key, site);
            else foreach (var call in calls[site.Caller]) sites.TryAdd(call.Key, call);
        }
        foreach (var (key, call) in now) sites.TryAdd(key, call);
        return ProgramCollections.Adopt(sites);
    }
}
