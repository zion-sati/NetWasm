// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Analysis;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class RewrittenBodyReaderTests
{
    [Fact]
    public void EachBodyGoesThroughTheRulesInTheirOrder()
    {
        var reader = new RewrittenBodyReader(new OneBody(), [new Rule(static depth => depth + 1), new Rule(static depth => depth * 10)]);

        Assert.Equal(20, reader.ReadMethodBody(ValidationTestData.Method()).MaxStack);
        Assert.Equal(20, reader.ReadMethodBody(ValidationTestData.Instance()).MaxStack);
        Assert.Throws<ArgumentNullException>("bodies", () => new RewrittenBodyReader(null!, []));
    }

    private sealed class Rule(Func<int, int> depth) : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body with { MaxStack = depth(body.MaxStack) };
    }

    private sealed class OneBody : IMethodBodyReader
    {
        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => new(method, 1, [], []);

        public CilMethodBody ReadMethodBody(MethodInstanceModel method) => new(method.Definition, 1, [], []);
    }
}
