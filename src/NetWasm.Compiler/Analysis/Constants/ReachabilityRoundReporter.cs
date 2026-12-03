// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;

namespace NetWasm.Compiler.Analysis.Constants;

/// <summary>Told of each reduction round's closure, as the reducing closure builder builds it.</summary>
internal interface IReachabilityRoundObserver
{
    /// <summary>
    /// Reports one round's program against the methods of the round before (null for the first) and how many bodies the
    /// round's reductions rewrote (zero for the last); returns this round's methods for the next round, or null when
    /// nothing watches.
    /// </summary>
    ReachabilityRoundMethods? Observe(int round, ReachableProgram program, int rewrittenBodies,
        ReachabilityRoundMethods? previous);
}

/// <summary>
/// A round's facts: its methods by their instances' canonical names, the types it allocates, its dispatch sites and
/// each site's targets by receiver.
/// </summary>
internal sealed record ReachabilityRoundMethods(IReadOnlySet<string> Names)
{
    public IReadOnlySet<string> AllocatedTypes { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    public IReadOnlySet<(string Caller, int Offset)> DispatchSites { get; init; } = new HashSet<(string, int)>();

    public IReadOnlySet<(string Caller, int Offset, string Receiver)> SiteTargets { get; init; } =
        new HashSet<(string, int, string)>();
}

// Reports, for each round, how many methods its closure has and how many it added and removed against the round
// before (event 4006), and the same for the facts a method's reachability rests on (event 4007): the allocated types,
// the dispatch sites and the sites' targets. They size what reusing a closure across rounds would have to retract and
// add: a round can keep its methods while a type's last allocation goes, which changes every slot use it was a
// target of. Only names are kept between rounds, not the program. It does nothing unless a logger takes its entries,
// as the diagnostic log does. The facts are trace entries, which a timing run leaves off: on a 230,000-method program
// their sets hold 18 million site targets, and building and comparing them takes about 20 s a round.
internal sealed class ReachabilityRoundReporter(ILogger<ReachabilityRoundReporter> logger) : IReachabilityRoundObserver
{
    private static readonly Action<ILogger, int, int, int, int, int, Exception?> LogRound =
        LoggerMessage.Define<int, int, int, int, int>(
            LogLevel.Information,
            new EventId(4006, "ReachabilityRound"),
            "Closure {Round}: {Methods:N0} methods, {Added:N0} added and {Removed:N0} removed since the round " +
            "before, {Rewritten:N0} bodies rewritten after it");

    private static readonly Action<ILogger, int, string, Exception?> LogFacts =
        LoggerMessage.Define<int, string>(
            LogLevel.Trace,
            new EventId(4007, "ReachabilityRoundFacts"),
            "Closure {Round} facts since the round before: {Facts}");

    private readonly ILogger<ReachabilityRoundReporter> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public ReachabilityRoundMethods? Observe(int round, ReachableProgram program, int rewrittenBodies,
        ReachabilityRoundMethods? previous)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (!_logger.IsEnabled(LogLevel.Information)) return null;
        var methods = Methods(program);
        var added = previous is null ? methods.Count : methods.Count(method => !previous.Names.Contains(method));
        var removed = previous?.Names.Count(method => !methods.Contains(method)) ?? 0;
        LogRound(_logger, round, methods.Count, added, removed, rewrittenBodies, null);
        if (!_logger.IsEnabled(LogLevel.Trace)) return new ReachabilityRoundMethods(methods);
        var facts = new ReachabilityRoundMethods(methods)
        {
            AllocatedTypes = program.AllocatedTypes.Select(static type => type.CanonicalName).ToHashSet(StringComparer.Ordinal),
            DispatchSites = program.DispatchCallSites.Values.Select(static site => (site.Caller, site.IlOffset)).ToHashSet(),
            SiteTargets = program.DispatchCallSites.Values
                .SelectMany(static site => site.Targets.Select(target =>
                    (site.Caller, site.IlOffset, target.ReceiverType.CanonicalName)))
                .ToHashSet(),
        };
        LogFacts(_logger, round, string.Join("; ",
            Delta("allocated types", facts.AllocatedTypes, previous?.AllocatedTypes),
            Delta("dispatch sites", facts.DispatchSites, previous?.DispatchSites),
            Delta("site targets", facts.SiteTargets, previous?.SiteTargets)), null);
        return facts;
    }

    private static string Delta<T>(string name, IReadOnlySet<T> current, IReadOnlySet<T>? previous)
    {
        var added = previous is null ? current.Count : current.Count(fact => !previous.Contains(fact));
        var removed = previous?.Count(fact => !current.Contains(fact)) ?? 0;
        return FormattableString.Invariant($"{current.Count:N0} {name} ({added:N0} added, {removed:N0} removed)");
    }

    // A method by its instance's canonical name, generic or not.
    private static HashSet<string> Methods(ReachableProgram program)
    {
        var methods = new HashSet<string>(program.Methods.Count + program.ConstructedMethods.Count,
            StringComparer.Ordinal);
        foreach (var body in program.Methods.Values) methods.Add(body.Method.CanonicalName);
        foreach (var name in program.ConstructedMethods.Keys) methods.Add(name);
        return methods;
    }
}

// The observer of builders made without one: nothing is reported or kept.
internal sealed class UntrackedRounds : IReachabilityRoundObserver
{
    public static UntrackedRounds Instance { get; } = new();

    public ReachabilityRoundMethods? Observe(int round, ReachableProgram program, int rewrittenBodies,
        ReachabilityRoundMethods? previous) => null;
}
