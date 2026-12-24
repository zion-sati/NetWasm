// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal sealed class RewrittenCallReader(
    IReachableMethodAnalyzer analyzer,
    IInlinedMethodOpener inlined,
    ICallArgumentConstantCollector arguments,
    ICallReachResolver reaches,
    IRemovedCallKeeper removed) : IRewrittenCallReader
{
    private readonly IReachableMethodAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IInlinedMethodOpener _inlined = inlined ?? throw new ArgumentNullException(nameof(inlined));
    private readonly ICallArgumentConstantCollector _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly ICallReachResolver _reaches = reaches ?? throw new ArgumentNullException(nameof(reaches));
    private readonly IRemovedCallKeeper _removed = removed ?? throw new ArgumentNullException(nameof(removed));

    public MethodCalls Read(MethodCalls started, CilMethodBody rewritten, CallReach reach, NonNullCalls nonNull)
    {
        var body = _analyzer.Analyze(new ReachableMethodRequest(started.Body.Method) { RewrittenBody = rewritten }).Body;
        // Before the calls are read: a method inlined into the new body is open to them.
        _inlined.Open(reach.Boundary, reach.Places, body);
        var calls = _arguments.Collect(body, nonNull);
        return _removed.Keep(started, new(body, calls, _reaches.Resolve(reach, calls)));
    }
}
