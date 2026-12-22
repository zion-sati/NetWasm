// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies.BlockCopyFixtures;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies;

// A temporary's load resolves to the producer of what it was stored from, only when it is stored once and read once
// in the copy's block, and nothing takes its address.
public sealed class TemporaryResolverTests
{
    private readonly TemporaryResolver _resolver = new();

    [Fact]
    public void ResolvesTheProducerOfTheStoredValueAndAddsTheLoadAndTheStoreToTheChain()
    {
        var site = Site(Copy("length through a temporary"));
        var chain = new List<int>();

        var producer = _resolver.Resolve(Load(site), site.Scan, chain);

        Assert.Equal(0, producer);
        Assert.Equal([4, 1], chain);
    }

    [Fact]
    public void ResolvesTheConversionAValueIsStoredFrom()
    {
        var site = Site(Copy("temporary converted from either branch"));
        var chain = new List<int>();

        var producer = _resolver.Resolve(Load(site), site.Scan, chain);

        Assert.Equal(CilOperation.ConvertNativeUInt, site.Scan.Instructions[producer!.Value].Operation);
        Assert.Equal(2, chain.Count);
    }

    [Theory]
    [InlineData("temporary stored twice")]
    [InlineData("temporary read twice")]
    [InlineData("temporary whose address is taken")]
    [InlineData("temporary read before its store")]
    [InlineData("branch target between the temporary's store and load")]
    [InlineData("temporary stored from either branch")]
    public void ResolvesNothingForATemporaryThatIsNotStoredOnceAndReadOnceInTheBlock(string shape)
    {
        var site = Site(Copy(shape));
        var chain = new List<int>();

        Assert.Null(_resolver.Resolve(Load(site), site.Scan, chain));
        Assert.Empty(chain);
    }

    // The last load of the int temporary, local 2.
    private static int Load(CopySite site) => site.Scan.Instructions.ToList().FindLastIndex(static instruction =>
        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: 2 } });
}
