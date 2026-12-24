// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

public sealed class ByRefArgumentFinderTests
{
    [Fact]
    public void AnAddressArgumentIsFound()
    {
        var method = ByRefFixtures.Empty(ByRefFixtures.Int, ByRefFixtures.Int);
        var arguments = new FixedArguments(ByRefFixtures.PairAddress);

        Assert.Equal([0, 1], new ByRefArgumentFinder(arguments).Find(method).Order());
        Assert.Equal([0, 1], arguments.Read);
    }

    [Fact]
    public void AnArgumentWhoseAddressIsTakenIsFoundAndAReadOneIsNot()
    {
        var method = ByRefFixtures.Body(new Methods(), ByRefFixtures.Method(1, ByRefFixtures.Void, ByRefFixtures.Pair, ByRefFixtures.Pair),
            ByRefFixtures.I(0, CilOperation.LoadArgument, ByRefFixtures.Index(0)),
            ByRefFixtures.I(1, CilOperation.Pop),
            ByRefFixtures.I(2, CilOperation.LoadArgumentAddress, ByRefFixtures.Index(1)),
            ByRefFixtures.I(3, CilOperation.Pop),
            ByRefFixtures.I(4, CilOperation.Return));

        Assert.Equal([1], new ByRefArgumentFinder(new FixedArguments(ByRefFixtures.Pair)).Find(method));
    }

    [Fact]
    public void RejectsMissingArguments() => Assert.Throws<ArgumentNullException>(() => new ByRefArgumentFinder(null!));
}
