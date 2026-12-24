// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ArgumentUses;

public sealed class ArgumentReplacementDeciderTests
{
    [Theory]
    [InlineData("StoreArgument", 1, true, true)]
    [InlineData("StoreArgument", 0, true, false)]
    [InlineData("LoadArgumentAddress", 1, false, true)]
    [InlineData("LoadArgumentAddress", 1, true, false)]
    [InlineData("LoadArgumentAddress", 0, false, false)]
    [InlineData("LoadArgument", 1, false, false)]
    public void AStoreOrAnAddressThatDoesMoreThanReadAFieldReplacesIt(string operation, int index, bool fieldOnly, bool replaced)
    {
        var reads = new GivenFieldReads(fieldOnly);
        var body = Body([], [I(0, CilOperation.Nop), I(1, Enum.Parse<CilOperation>(operation), Local(index)), I(2, CilOperation.Return)]);

        Assert.Equal(replaced, new ArgumentReplacementDecider(reads).IsReplaced(body, 1));
        Assert.Equal(operation == "LoadArgumentAddress" ? [1] : [], reads.Asked);
    }

    [Fact]
    public void ItNeedsABody() =>
        Assert.Throws<ArgumentNullException>(() => new ArgumentReplacementDecider(new GivenFieldReads(true)).IsReplaced(null!, 0));
}
