// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class LoopVectorizerSequenceTests
{
    [Fact]
    public void TheConditionalRewriterTakesWhatTheElementwiseOneReturns()
    {
        var bodies = Enumerable.Range(0, 3).Select(static depth => Body(depth)).ToArray();
        var elementwise = new Rewriter(bodies[1]);
        var conditional = new Rewriter(bodies[2]);

        var result = new LoopVectorizerSequence(elementwise, conditional).Rewrite(bodies[0]);

        Assert.Same(bodies[0], elementwise.Received);
        Assert.Same(bodies[1], conditional.Received);
        Assert.Same(bodies[2], result);
    }

    private static CilMethodBody Body(int maxStack)
    {
        var assembly = new AssemblyIdentity("fixture");
        return new(new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 1),
            maxStack, [], []);
    }

    private sealed class Rewriter(CilMethodBody result) : IElementwiseLoopVectorizer, IConditionalLoopVectorizer
    {
        public CilMethodBody? Received { get; private set; }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Received = body;
            return result;
        }
    }
}
