// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.DeadValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DeadValues;

// The rule asks for dead values to be removed only where the body pops one.
public sealed class PoppedValueRuleTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyABodyThatPopsAValueIsRewritten(bool pops)
    {
        var body = Body(pops);
        var rewritten = Body(pops);

        Assert.Same(pops ? rewritten : body, new PoppedValueRule(new Fixed(rewritten)).Rewrite(body));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new PoppedValueRule(null!));
        Assert.Throws<ArgumentNullException>(() => new PoppedValueRule(new Fixed(Body(true))).Rewrite(null!));
    }

    private static CilMethodBody Body(bool pops)
    {
        var fixture = new AssemblyIdentity("fixture");
        var code = new CilBuilder().Op(CilOperation.LoadNull).Op(pops ? CilOperation.Pop : CilOperation.Throw);
        return new(new(new(fixture, 0x06000001), new(fixture, 0x02000001), "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 1),
            1, ImmutableArray<CliValueKind>.Empty, code.Return().Build());
    }

    private sealed class Fixed(CilMethodBody rewritten) : IDeadValueEliminator
    {
        public CilMethodBody Rewrite(CilMethodBody body) => rewritten;
    }
}
