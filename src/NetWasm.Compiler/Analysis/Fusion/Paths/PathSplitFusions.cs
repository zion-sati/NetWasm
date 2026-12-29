// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// The body with a new object's path split from the others it meets, and again where the object made next on that path meets
// another value. The rounds that expose the objects first take out the paths that never run. On a path of its own, a test
// of the object's type is one the method's rounds decide, which can leave the last thing that hid its uses.
internal sealed class PathSplitFusions(
    IInliningRounds fusions,
    IInliningRounds exposing,
    IInliningRounds settling,
    IInliningRounds passing,
    IObjectPathSplitter paths,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks) : IFusionAttempts
{
    private readonly IInliningRounds _fusions = fusions ?? throw new ArgumentNullException(nameof(fusions));
    private readonly IInliningRounds _exposing = exposing ?? throw new ArgumentNullException(nameof(exposing));
    private readonly IInliningRounds _settling = settling ?? throw new ArgumentNullException(nameof(settling));
    private readonly IInliningRounds _passing = passing ?? throw new ArgumentNullException(nameof(passing));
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
        var fused = body;
        for (var splits = 0; splits < MaximumSplits; splits++)
        {
            var exposed = _exposing.Inline(Validated(method, fused));
            var split = _paths.Split(exposed);
            if (ReferenceEquals(split, exposed))
            {
                // What the objects are passed to may give one of them, or a new one, where the paths then meet.
                var opened = _passing.Inline(Validated(method, exposed));
                split = ReferenceEquals(opened, exposed) ? opened : _paths.Split(opened);
                if (ReferenceEquals(split, opened)) yield break;
            }

            // A box is replaced by what exposes objects, which the fusions begin with only where there is an object as well.
            fused = _fusions.Inline(Validated(method, _settling.Inline(Validated(method, split))));
            yield return fused;
        }
    }

    private ManagedMethodBody Validated(MethodInstanceModel method, CilMethodBody body) =>
        new(method, _stacks.Validate(_graphs.Build(body)));
}
