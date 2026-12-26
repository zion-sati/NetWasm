// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.ValueSets.Audit;

// A method nothing reached stops at its start, and a reached one where a withheld arm begins and after an instruction that never
// ends: all other code that does not run is behind one of those.
internal sealed class AuditStopFinder(IWithheldArmFinder arms, IWithheldRestFinder rests) : IAuditStopFinder
{
    private const string Audit = "NetWasm value set audit: ";

    private readonly IWithheldArmFinder _arms = arms ?? throw new ArgumentNullException(nameof(arms));
    private readonly IWithheldRestFinder _rests = rests ?? throw new ArgumentNullException(nameof(rests));

    public ImmutableArray<AuditedBody> Find(ImmutableArray<ManagedMethodBody> bodies, ValueFlowResult found)
    {
        ArgumentNullException.ThrowIfNull(found);
        var reached = found.Methods.ToDictionary(static method => method.Body.Method.CanonicalName, StringComparer.Ordinal);
        return
        [
            .. bodies.Select(body => new AuditedBody(body.Method, body.Body, Stops(body, reached, found.Graph)))
                .Where(static body => !body.Stops.IsEmpty),
        ];
    }

    private ImmutableArray<AuditStop> Stops(ManagedMethodBody body, Dictionary<string, ValueFlowMethod> reached, ValueFlowGraph graph)
    {
        var name = body.Method.CanonicalName;
        if (!reached.TryGetValue(name, out var method))
            return [new(body.Body.Instructions[0].Offset, $"{Audit}{name} runs, and no call of it was found")];
        return
        [
            .. _arms.Find(method, graph).GroupBy(static arm => arm.Target).Select(target => new AuditStop(target.Key,
                $"{Audit}{name} takes " + string.Join(" or ", target.Select(static arm =>
                    $"its branch at {arm.Branch:x4} for {arm.Accepted}, where only {arm.Arriving} was found")))),
            .. _rests.Find(method).Select(rest => new AuditStop(rest.Offset,
                $"{Audit}{name} runs on after {rest.Offset:x4}, which nothing found lets end") { After = true }),
        ];
    }
}
