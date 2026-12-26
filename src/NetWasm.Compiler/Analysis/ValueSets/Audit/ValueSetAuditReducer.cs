// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Audit;

// A qualification build (VALUE_SET_REACHABILITY_DESIGN.md, 5.3): code the value sets would leave out stays, and fails where it
// starts. It follows everything the analysis can, so it checks more than a compile leaves out. The generic cycle cutoff's
// bodies are no program code, and nothing may rewrite them. The program may catch what a stop throws, so the methods its host
// calls throw it again where they return.
internal sealed class ValueSetAuditReducer(
    IValueFlowRunner runner,
    IAuditStopFinder stops,
    IAuditStopInserter inserter,
    IAuditReturnChecker returns) : IReachableProgramReducer
{
    private readonly IValueFlowRunner _runner = runner ?? throw new ArgumentNullException(nameof(runner));
    private readonly IAuditStopFinder _stops = stops ?? throw new ArgumentNullException(nameof(stops));
    private readonly IAuditStopInserter _inserter = inserter ?? throw new ArgumentNullException(nameof(inserter));
    private readonly IAuditReturnChecker _returns = returns ?? throw new ArgumentNullException(nameof(returns));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        var runs = _runner.Run(program, roots, [ValueFlowScope.EnumsBooleansAndNull]);
        var changed = _stops.Find(runs.Bodies, runs.Results[0])
            .Where(static audited => audited.Body.GenericRecursion is null)
            .ToImmutableDictionary(static audited => audited.Method.CanonicalName,
                audited => _inserter.Insert(audited.Body, audited.Stops), StringComparer.Ordinal);
        if (changed.IsEmpty) return changed;
        var called = program.Exports.Select(static export => export.Method).ToHashSet();
        if (program.EntryPoint is { } entry) called.Add(entry.Key);
        return changed.SetItems(runs.Bodies.Where(body => called.Contains(body.Method.Definition.Key) && body.Body.GenericRecursion is null)
            .Select(body => KeyValuePair.Create(body.Method.CanonicalName,
                _returns.Check(changed.GetValueOrDefault(body.Method.CanonicalName, body.Body)))));
    }
}
