// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

public sealed class ReturnedArgumentStructLocalScalarReplacerTests
{
    private static readonly CilMethodBody Body = ReturnedArgumentsKit.Body([], [], new CilBuilder().Return());

    [Fact]
    public void TheCallsChangeBeforeTheLocalsSplit() =>
        Assert.Equal(["Pop", "Nop", "Return"], Lines(new ReturnedArgumentStructLocalScalarReplacer(new Splitter(), new Calls()).Rewrite(Body)));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentStructLocalScalarReplacer(null!, new Calls()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentStructLocalScalarReplacer(new Splitter(), null!));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArgumentStructLocalScalarReplacer(new Splitter(), new Calls()).Rewrite(null!));
    }

    private static CilMethodBody Prefixed(CilMethodBody body, CilOperation operation) =>
        body with { Instructions = [new(0, 1, operation, new CilOperand.None()), .. body.Instructions.Select(static line => line with { Offset = line.Offset + 1, NextOffset = line.NextOffset + 1 })] };

    private sealed class Splitter : IStructLocalScalarReplacer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => Prefixed(body, CilOperation.Pop);
    }

    private sealed class Calls : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => Prefixed(body, CilOperation.Nop);
    }
}
