// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// A call may always end where the callee's body is not what runs, or the program holds none: only a body that runs shows that
// nothing in it returns. So may a call that needs the JavaScript host the program lacks: NW1023 names what the code after it reaches
// at every level.
internal sealed class EndingMethodSeeder(
    IEntryLookup<string, ManagedMethodBody> bodies,
    IRunningBodyClassifier running,
    ValueFlowGraph graph) : IMethodValueSeeder
{
    private readonly IEntryLookup<string, ManagedMethodBody> _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IRunningBodyClassifier _running = running ?? throw new ArgumentNullException(nameof(running));
    private readonly ValueFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));

    public void Seed(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.Definition.RequiresJavaScriptHost || !_running.Runs(method.Definition) || !_bodies.TryGetValue(method.CanonicalName, out _))
            _graph.Connect(ValueSource.Constant(ValueSet.Of(1)), ValueNodeKey.End(method));
    }
}
