// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// A comparison whose group never opened (TypeSwitchLedger) is false in every run: one Type object exists per type, and
// nothing in the program makes this one. Its rewrite (TypeComparisonSite.Unequal) and the branch it decides keep every
// instruction's offset, as erasure does, so the facts the closure took from the body's other instructions, its call
// sites and the receiver flow's sites still name them. The groups inside a group that never opened are erased with it.
//
// Each closure build analyzes the methods from their sources, so a later build decides each comparison again; but a
// body a reduction rewrote after a build folded it keeps that build's fold (KeptFoldVerifier). The work is linear in the
// folded bodies.
internal sealed class TypeSwitchFolder(
    IKeptFoldVerifier keptFolds,
    ITypeSwitchClosedGroupFinder groups,
    ITypeSwitchBodyFolder bodies,
    ITypeSwitchFoldObserver observer) : ITypeSwitchFolder
{
    private readonly IKeptFoldVerifier _keptFolds = keptFolds ?? throw new ArgumentNullException(nameof(keptFolds));
    private readonly ITypeSwitchClosedGroupFinder _groups = groups ?? throw new ArgumentNullException(nameof(groups));
    private readonly ITypeSwitchBodyFolder _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly ITypeSwitchFoldObserver _observer = observer ?? throw new ArgumentNullException(nameof(observer));
    // The types each method's body had folded in the last build.
    private Dictionary<string, ImmutableArray<CliTypeIdentity>> _lastFolds = new(StringComparer.Ordinal);
    private int _builds;

    public ImmutableArray<CliTypeIdentity> Fold(TypeSwitchFoldRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _builds++;
        var switches = request.Switches;
        if (switches.HasWork(request.Reads))
        {
            throw new InvalidOperationException("The closure finished with comparisons with typeof that can still open.");
        }
        _keptFolds.Verify(switches, request.RewrittenBodies, _lastFolds);

        var folded = new SortedDictionary<string, CliTypeIdentity>(StringComparer.Ordinal);
        var kept = new HashSet<string>(StringComparer.Ordinal);
        var folds = new Dictionary<string, ImmutableArray<CliTypeIdentity>>(StringComparer.Ordinal);
        var compared = ImmutableArray.CreateBuilder<ManagedMethodBody>();
        var comparisons = 0;
        foreach (var (name, method) in switches.Methods)
        {
            comparisons += method.Analysis.TypeSwitchGroups.Length;
            var found = _groups.Find(name, method, switches);
            foreach (var type in found.Open) kept.Add(type.CanonicalName);
            if (found.Closed.IsEmpty)
            {
                compared.Add(method.Analysis.Body);
                continue;
            }

            foreach (var group in found.Closed) folded.TryAdd(group.Type.CanonicalName, group.Type);
            var body = _bodies.Fold(method.Analysis.Body, found.Closed);
            if (!found.Open.IsEmpty) compared.Add(body);
            if (method.Analysis.Method.IsConstructed) request.ConstructedMethods[name] = body;
            else request.Methods[method.Analysis.Method.Definition.Key] = body;
            folds.Add(name, [.. found.Closed.Select(static group => group.Type).Distinct()]);
        }
        _lastFolds = folds;
        switches.Folded.UnionWith(folds.Keys);
        kept.ExceptWith(folded.Keys);
        _observer.Observe(new(_builds, comparisons, switches.Methods.Count, folded.Count, kept.Count, switches.Scans,
            folds.Count)
        {
            FoldedTypes = [.. folded.Keys],
            KeptTypes = [.. kept],
            Compared = compared.ToImmutable(),
        });
        return [.. folded.Values];
    }
}
