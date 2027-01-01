// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Every block and every protected block of the method stands once, with a label where more than one of them goes on. A row
// of protected blocks that each may go on past the next one keeps its size, where the code of each way on, laid out after
// the block that takes it, would double with every such block.
internal sealed class LabeledMethodLayoutBuilder(
    IExceptionGroupStructurer exceptionGroups,
    INestedGroupRangeStructurer ranges,
    IExceptionGroupCollector groups) : IStructuredMethodLayoutBuilder
{
    private readonly IExceptionGroupStructurer _exceptionGroups =
        exceptionGroups ?? throw new ArgumentNullException(nameof(exceptionGroups));
    private readonly INestedGroupRangeStructurer _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));
    private readonly IExceptionGroupCollector _groups = groups ?? throw new ArgumentNullException(nameof(groups));

    public StructuredMethodLayout Build(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var method = validated.Graph.MethodBody;
        var state = new ControlFlowStructuringState(validated);
        var built = _exceptionGroups.Structure(state, method.ExceptionRegions);
        var start = validated.Graph.Entry.StartOffset;
        var body = _ranges.Structure(state, start, method.Instructions[^1].NextOffset - start, built);
        var topLevel = built.Select(group => (group.TryOffset, group.TryLength)).ToHashSet();
        return new(body, [.. _groups.Collect(new StructuredMethodDraft(validated, body, [], []))
            .Where(group => topLevel.Contains((group.TryOffset, group.TryLength)))]);
    }
}
