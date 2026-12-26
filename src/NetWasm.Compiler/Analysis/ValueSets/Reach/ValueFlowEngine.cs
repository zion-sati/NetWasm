// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// Both found together from nothing (VALUE_SET_REACHABILITY_DESIGN.md, 3 and 4.6): methods and blocks run as they are reached,
// and the values they add reach more.
internal sealed class ValueFlowEngine(
    IValueFlowRootOpener roots,
    IMethodOpener methods,
    IBlockOpener blocks,
    IUnsetFieldSeeder unsetFields,
    ValueFlowGraph graph,
    RunningCode code) : IValueFlowEngine
{
    private readonly IValueFlowRootOpener _roots = roots ?? throw new ArgumentNullException(nameof(roots));
    private readonly IMethodOpener _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IBlockOpener _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
    private readonly IUnsetFieldSeeder _unsetFields = unsetFields ?? throw new ArgumentNullException(nameof(unsetFields));
    private readonly ValueFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    private readonly RunningCode _code = code ?? throw new ArgumentNullException(nameof(code));

    public ValueFlowResult Run()
    {
        _roots.Open();
        do Settle();
        while (_unsetFields.Seed());
        return new(_graph, _code.Methods);
    }

    private void Settle()
    {
        do
        {
            while (_code.TryTakeMethod(out var method)) _methods.Open(method);
            while (_code.TryTakeBlock(out var next)) _blocks.Open(next.Method, next.Block, next.Part);
            _graph.Propagate();
        }
        while (!_code.IsSettled);
    }
}
