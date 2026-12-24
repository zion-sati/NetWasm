// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies.BlockCopyFixtures;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies;

// A block copy's operands are read as the destination, the source and the length, three slots below the top of its stack,
// and only when all three are traced.
public sealed class CopyOperandReaderTests
{
    private readonly CopySite _site = Site(Copy("sizeof through converted addresses"));

    [Fact]
    public void ReadsTheDestinationTheSourceAndTheLengthWithTheInstructionsThatCarriedThem()
    {
        var addresses = new FakeAddresses(1, 0);
        var lengths = new FakeLengths(new CopyLength(null, Big));

        var operands = new CopyOperandReader(addresses, lengths).Read(_site.Scan, _site.Consumer, 3);

        Assert.Equal(1, operands!.Destination);
        Assert.Equal(0, operands.Source);
        Assert.Equal(new CopyLength(null, Big), operands.Length);
        Assert.Equal([10, 11, 12], operands.Chain);
        Assert.Equal([0, 1], addresses.Slots);
        Assert.Equal([2], lengths.Slots);
        Assert.All(addresses.Consumers.Concat(lengths.Consumers), consumer => Assert.Equal(_site.Consumer, consumer));
    }

    [Fact]
    public void ReadsNothingWhenTheDestinationIsNotTraced()
    {
        var addresses = new FakeAddresses(null, 0);
        var lengths = new FakeLengths(new CopyLength(null, Big));

        Assert.Null(new CopyOperandReader(addresses, lengths).Read(_site.Scan, _site.Consumer, 3));
        Assert.Equal([0], addresses.Slots);
        Assert.Empty(lengths.Slots);
    }

    [Fact]
    public void ReadsNothingWhenTheSourceIsNotTraced()
    {
        var addresses = new FakeAddresses(1, null);
        var lengths = new FakeLengths(new CopyLength(null, Big));

        Assert.Null(new CopyOperandReader(addresses, lengths).Read(_site.Scan, _site.Consumer, 3));
        Assert.Equal([0, 1], addresses.Slots);
        Assert.Empty(lengths.Slots);
    }

    [Fact]
    public void ReadsNothingWhenTheLengthIsNotTraced()
    {
        Assert.Null(new CopyOperandReader(new FakeAddresses(1, 0), new FakeLengths(null)).Read(_site.Scan, _site.Consumer, 3));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new CopyOperandReader(null!, new FakeLengths(null)));
        Assert.Throws<ArgumentNullException>(() => new CopyOperandReader(new FakeAddresses(null, null), null!));
    }

    // Finds the destination for the first address it is asked for and the source for the second.
    private sealed class FakeAddresses(int? destination, int? source) : ICopyAddressResolver
    {
        public List<int> Slots { get; } = [];

        public List<int> Consumers { get; } = [];

        public int? Resolve(CopyScan scan, int consumer, int slot, List<int> chain)
        {
            Slots.Add(slot);
            Consumers.Add(consumer);
            chain.Add(10 + slot);
            return slot == 0 ? destination : source;
        }
    }

    private sealed class FakeLengths(CopyLength? length) : ICopyLengthResolver
    {
        public List<int> Slots { get; } = [];

        public List<int> Consumers { get; } = [];

        public CopyLength? Resolve(CopyScan scan, int consumer, int slot, List<int> chain)
        {
            Slots.Add(slot);
            Consumers.Add(consumer);
            chain.Add(10 + slot);
            return length;
        }
    }
}
