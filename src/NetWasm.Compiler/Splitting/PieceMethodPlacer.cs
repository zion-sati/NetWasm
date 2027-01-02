// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Splitting;

/// <summary>
/// A lambda moves to its piece. Any other method moves to piece P when it runs before every piece but P loads, so only P's
/// load can lead to it. Two pieces that share a method, or that it takes together, leave it in the main module. A method that
/// never runs may be anywhere, and moves to the largest piece to keep it out of the main module.
/// </summary>
internal sealed class PieceMethodPlacer : IPieceMethodPlacer
{
    public ImmutableArray<CodeSplittingPiecePlan> Place(ReachableProgram program, IReadOnlySet<EntityKey> library,
        ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> roots,
        IReadOnlyDictionary<string, MethodsBeforeLoad> before, MethodsBeforeLoad everRun)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(everRun);
        var pinned = Pinned(program, library);
        var placed = roots.Keys.ToDictionary(piece => piece, _ => new List<Candidate>(), StringComparer.Ordinal);
        var neverRun = new List<Candidate>();
        foreach (var candidate in Candidates(program))
        {
            if (pinned.Contains(candidate.Definition) || program.GeneratedCallees.Contains(candidate.Name)) continue;
            if (Owner(candidate, roots, before) is { } owner) placed[owner].Add(candidate);
            else if (!Runs(candidate, everRun)) neverRun.Add(candidate);
        }
        // A piece nothing else is in stays empty, which the planner reports.
        if (placed.Values.MaxBy(static methods => methods.Count) is { Count: > 0 } largest) largest.AddRange(neverRun);
        return
        [
            .. roots.Keys.Select(piece => new CodeSplittingPiecePlan(piece,
                [.. placed[piece].Where(static method => !method.Constructed).Select(static method => method.Definition)],
                placed[piece].Where(static method => method.Constructed).Select(static method => method.Name)
                    .ToImmutableHashSet(StringComparer.Ordinal))),
        ];
    }

    // The program's own roots stay where the host and the runtime find them.
    private static HashSet<EntityKey> Pinned(ReachableProgram program, IReadOnlySet<EntityKey> library)
    {
        var pinned = new HashSet<EntityKey>(library);
        pinned.UnionWith(program.Exports.Select(static export => export.Method));
        if (program.EntryPoint is { } entry) pinned.Add(entry.Key);
        pinned.UnionWith(program.ModuleInitializers);
        pinned.UnionWith(program.NativeCallbacks.Values.Select(static callback => callback.Definition.Key));
        foreach (var callback in program.HostCallbacks)
        {
            pinned.Add(callback.ImportMethod);
            pinned.Add(callback.Invoke.Definition.Key);
        }
        return pinned;
    }

    private static IEnumerable<Candidate> Candidates(ReachableProgram program) =>
        program.Methods.Select(static entry => new Candidate(entry.Key, entry.Value.Method.CanonicalName, Constructed: false))
            .Concat(program.ConstructedMethods.Select(static entry =>
                new Candidate(entry.Value.Method.Definition.Key, entry.Key, Constructed: true)));

    private static string? Owner(Candidate method, ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> roots,
        IReadOnlyDictionary<string, MethodsBeforeLoad> before)
    {
        var owners = roots.Where(root => root.Value.Contains(method.Definition)).Select(static root => root.Key).Take(2).ToArray();
        if (owners.Length == 0) owners = [.. roots.Keys.Where(piece => !Runs(method, before[piece])).Take(2)];
        return owners.Length == 1 ? owners[0] : null;
    }

    private static bool Runs(Candidate method, MethodsBeforeLoad methods) =>
        method.Constructed ? methods.Constructed.Contains(method.Name) : methods.Methods.Contains(method.Definition);

    // A method by definition, or a constructed generic method by canonical name.
    private readonly record struct Candidate(EntityKey Definition, string Name, bool Constructed);
}
