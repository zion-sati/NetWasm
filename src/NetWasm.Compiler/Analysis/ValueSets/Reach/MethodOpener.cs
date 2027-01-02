// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// Its class's constructor may run then, and its body starts at its first block. One without a body gives any value, besides
// what its kind does.
internal sealed class MethodOpener(
    IEntryLookup<string, ManagedMethodBody> bodies,
    IValueFlowSummarizer summarizer,
    IReadOnlyList<IMethodValueSeeder> seeders,
    IClassConstructorStarter classConstructors,
    IUnseenValueConnector unseen,
    RunningCode code) : IMethodOpener
{
    private readonly IEntryLookup<string, ManagedMethodBody> _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IValueFlowSummarizer _summarizer = summarizer ?? throw new ArgumentNullException(nameof(summarizer));
    private readonly IReadOnlyList<IMethodValueSeeder> _seeders = seeders ?? throw new ArgumentNullException(nameof(seeders));
    private readonly IClassConstructorStarter _classConstructors = classConstructors ?? throw new ArgumentNullException(nameof(classConstructors));
    private readonly IUnseenValueConnector _unseen = unseen ?? throw new ArgumentNullException(nameof(unseen));
    private readonly RunningCode _code = code ?? throw new ArgumentNullException(nameof(code));

    public void Open(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        _classConstructors.Start(method.DeclaringType);
        foreach (var seeder in _seeders) seeder.Seed(method);
        if (!_bodies.TryGetValue(method.CanonicalName, out var body))
        {
            _unseen.Connect(ValueNodeKey.Return(method), method.Signature.ReturnSignatureType, "a method without a body");
            return;
        }
        _code.Enter(new(body, _summarizer.Summarize(body), new bool[body.ControlFlow.Graph.Blocks.Length]));
    }
}
