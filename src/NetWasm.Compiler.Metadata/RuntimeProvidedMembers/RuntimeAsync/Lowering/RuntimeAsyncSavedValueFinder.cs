// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncSavedValueFinder : IRuntimeAsyncSavedValueFinder
{
    private readonly IByRefLikeChecker _byRefLike;
    private readonly ICilLivenessAnalyzer _liveness;

    public RuntimeAsyncSavedValueFinder(IByRefLikeChecker byRefLike, ICilLivenessAnalyzer liveness)
    {
        _byRefLike = byRefLike ?? throw new ArgumentNullException(nameof(byRefLike));
        _liveness = liveness ?? throw new ArgumentNullException(nameof(liveness));
    }

    public ImmutableArray<RuntimeAsyncSite> Find(
        RuntimeAsyncMethod method,
        CilMethodBody body,
        IReadOnlyList<CilBodyLocal> locals,
        ImmutableArray<RuntimeAsyncSite> sites)
    {
        var parameters = method.Parameters;
        var firstArgument = method.Method.FirstParameterArgument;
        var liveness = _liveness.Analyze(body,
            CilAddressUses.Compute(body, firstArgument + parameters.Length, _byRefLike.Check),
            [.. sites.Select(site => site.Offset)]);
        var saveable = locals
            .Select((local, index) => (Local: local, Index: index))
            .Where(pair => !pair.Local.Pinned && pair.Local.Type.Shape != CliTypeShape.ManagedByReference &&
                !_byRefLike.Check(pair.Local.Type))
            .ToDictionary(pair => pair.Index);
        // Each await's live values, in index order: from its live sets, not a test of every variable at every await.
        return [.. sites.Select(site =>
        {
            var (liveLocals, liveArguments) = liveness.LiveAfter(site.Offset);
            return (Site: site, Locals: liveLocals, Arguments: liveArguments);
        }).Select(live => live.Site with
        {
            Saved =
            [
                .. live.Arguments.Where(argument => argument >= firstArgument)
                    .Select(argument => new RuntimeAsyncSavedValue(parameters[argument - firstArgument], argument, null)),
                .. live.Locals.Where(saveable.ContainsKey)
                    .Select(local => new RuntimeAsyncSavedValue(saveable[local].Local.Type, null, saveable[local].Local)),
                // A leaf await reads its awaited value again once it resumes, to take the result.
                .. live.Site.DirectCallOffset is null && !live.Site.IsAwaiter
                    ? [new RuntimeAsyncSavedValue(live.Site.Temporary.Type, null, live.Site.Temporary)]
                    : Array.Empty<RuntimeAsyncSavedValue>(),
                .. live.Site.Spills.Select(spill => new RuntimeAsyncSavedValue(spill.Type, null, spill)),
            ],
        })];
    }
}
