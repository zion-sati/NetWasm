// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Outlines;
using NetWasm.FastEdits.Rewriting;

namespace NetWasm.FastEdits.Checks;

/// <summary>Lets Avalonia's own task make what the page has from the quick path.</summary>
internal sealed class XamlStepChecker(IQuickRewriter rewriter, IXamlTaskRunner tasks, IAssemblyOutliner outliner) : IEditChecker
{
    private readonly IQuickRewriter _rewriter = rewriter ?? throw new ArgumentNullException(nameof(rewriter));
    private readonly IXamlTaskRunner _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
    private readonly IAssemblyOutliner _outliner = outliner ?? throw new ArgumentNullException(nameof(outliner));

    public void Check(SessionState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        // What the page has may be the task's own work.
        if (state.XamlTask is not { } task || ReferenceEquals(state.Last.Output, state.Shown)) return;
        var built = Outline(_tasks.Run(state.Build, task, state.Shown, cancellationToken));
        var placed = Outline(_rewriter.Rewrite(state.Last, state.Shown));
        if (built.FindDifference(placed) is { } difference) throw new NoFastEditsException($"Avalonia's step makes something else in a build: {difference}.");
    }

    private AssemblyOutline Outline(EmittedAssembly assembly) => _outliner.Outline(assembly.Assembly, assembly.Symbols);
}
