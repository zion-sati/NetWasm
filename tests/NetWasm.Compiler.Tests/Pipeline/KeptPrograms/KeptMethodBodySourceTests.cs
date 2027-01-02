// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class KeptMethodBodySourceTests
{
    [Fact]
    public void TheBodyIsAnalyzedOnceWhenItIsAskedFor()
    {
        var body = Body(Edited);
        var analyzer = new CountingAnalyzer(body);
        var source = new KeptMethodBodySource(Edited, body.Facts, null, analyzer);

        Assert.Same(body.Facts, source.Facts);
        Assert.False(source.WasRead);
        Assert.Empty(analyzer.Asked);
        Assert.Same(body.ControlFlow, source.ControlFlow);
        Assert.Same(body.ControlFlow, source.ControlFlow);
        Assert.Equal([Edited], analyzer.Asked);
        Assert.Same(body.Body, source.Settled);
        Assert.Null(analyzer.Rewritten);
    }

    // A compile that asks nothing of the method keeps it again without analyzing it.
    [Fact]
    public void ARewrittenBodyIsKeptAgainAsItIs()
    {
        var body = Body(Edited);
        var rewritten = body.Body with { MaxStack = 9 };
        var analyzer = new CountingAnalyzer(body);
        var source = new KeptMethodBodySource(Edited, body.Facts, rewritten, analyzer);

        Assert.Same(rewritten, source.Settled);
        Assert.False(source.WasRead);
        Assert.Same(body.ControlFlow, source.ControlFlow);
        Assert.Same(rewritten, analyzer.Rewritten);
        Assert.Same(rewritten, source.Settled);
    }

    private sealed class CountingAnalyzer(ManagedMethodBody body) : IKeptMethodAnalyzer
    {
        public List<MethodInstanceModel> Asked { get; } = [];

        public CilMethodBody? Rewritten { get; private set; }

        public ValidatedControlFlowGraph Analyze(MethodInstanceModel method, CilMethodBody? rewritten)
        {
            Rewritten = rewritten;
            Asked.Add(method);
            return body.ControlFlow;
        }
    }
}
