// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// The body fused as it is, then with a new object's path split from the others it meets, and again where the object made
// next on that path meets another value. A split has grown the body already, so its fusions are rounds of their own, which
// may be held to less. The rounds that expose the objects first take out the paths that never run.
internal sealed class SplitPathFusions(
    IInliningRounds fusions,
    IInliningRounds splitFusions,
    IInliningRounds exposing,
    IObjectPathSplitter paths,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks) : IFusionAttempts
{
    private readonly IInliningRounds _fusions = fusions ?? throw new ArgumentNullException(nameof(fusions));
    private readonly IInliningRounds _splitFusions = splitFusions ?? throw new ArgumentNullException(nameof(splitFusions));
    private readonly IInliningRounds _exposing = exposing ?? throw new ArgumentNullException(nameof(exposing));
    private readonly IObjectPathSplitter _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    // Each split copies instructions, so their number bounds what a method grows by.
    internal const int MaximumSplits = 4;

    public IEnumerable<CilMethodBody> Attempt(MethodInstanceModel method, CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        return Attempts(method, body);
    }

    private IEnumerable<CilMethodBody> Attempts(MethodInstanceModel method, CilMethodBody body)
    {
        var fused = _fusions.Inline(Validated(method, body));
        yield return fused;
        for (var splits = 0; splits < MaximumSplits; splits++)
        {
            var exposed = _exposing.Inline(Validated(method, fused));
            var split = _paths.Split(exposed);
            if (ReferenceEquals(split, exposed)) yield break;
            fused = _splitFusions.Inline(Validated(method, split));
            yield return fused;
        }
    }

    private ManagedMethodBody Validated(MethodInstanceModel method, CilMethodBody body) =>
        new(method, _stacks.Validate(_graphs.Build(body)));
}
