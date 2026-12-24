// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies.BlockCopyFixtures;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies;

// The local an address operand carries, behind native-int conversions, Unsafe's views and temporaries, with every
// instruction it passed through in the chain.
public sealed class CopyAddressResolverTests
{
    [Fact]
    public void ResolvesAnAddressBehindConversions()
    {
        var site = Site(Copy("sizeof through converted addresses"));
        var destination = new List<int>();
        var source = new List<int>();
        var resolver = Resolver(isView: false);

        Assert.Equal(1, resolver.Resolve(site.Scan, site.Consumer, site.StackLength - 3, destination));
        Assert.Equal(0, resolver.Resolve(site.Scan, site.Consumer, site.StackLength - 2, source));
        Assert.Equal([1, 0], destination);
        Assert.Equal([3, 2], source);
    }

    [Fact]
    public void ResolvesAnAddressBehindAnUnsafeView()
    {
        var site = Site(Copy("addresses through AsRef"));
        var chain = new List<int>();

        Assert.Equal(1, Resolver(isView: true).Resolve(site.Scan, site.Consumer, site.StackLength - 3, chain));
        Assert.Equal([1, 0], chain);
    }

    [Fact]
    public void AnyOtherCallIsNoView()
    {
        var site = Site(Copy("addresses through AsRef"));
        var chain = new List<int>();

        Assert.Null(Resolver(isView: false).Resolve(site.Scan, site.Consumer, site.StackLength - 3, chain));
        Assert.Empty(chain);
    }

    [Fact]
    public void AViewOfAValueTwoPathsProduceResolvesNothing()
    {
        var site = Site(Copy("viewed destination from either branch"));
        var chain = new List<int>();

        Assert.Null(Resolver(isView: true).Resolve(site.Scan, site.Consumer, site.StackLength - 3, chain));
        Assert.Equal([site.Scan.Instructions.ToList().FindIndex(static instruction => instruction.Operation == CilOperation.Call)], chain);
    }

    [Fact]
    public void AConversionOfAValueTwoPathsProduceResolvesNothing()
    {
        var site = Site(Copy("converted destination from either branch"));
        var chain = new List<int>();

        Assert.Null(Resolver(isView: false).Resolve(site.Scan, site.Consumer, site.StackLength - 3, chain));
        Assert.Single(chain);
    }

    [Fact]
    public void ContinuesFromTheProducerATemporaryResolvesTo()
    {
        var site = Site(Copy("length through a temporary"));
        var chain = new List<int>();
        var temporaries = new FakeTemporaries(2);

        var local = Resolver(isView: false, temporaries).Resolve(site.Scan, site.Consumer, site.StackLength - 1, chain);

        Assert.Equal(1, local);
        Assert.Equal([2], chain);
        Assert.Equal([4], temporaries.Loads);
    }

    [Fact]
    public void ResolvesNothingForATemporaryItCannotResolve()
    {
        var site = Site(Copy("length through a temporary"));

        Assert.Null(Resolver(isView: false, new FakeTemporaries(null))
            .Resolve(site.Scan, site.Consumer, site.StackLength - 1, []));
    }

    [Fact]
    public void ResolvesNothingForAValueTwoPathsProduce()
    {
        var site = Site(Copy("destination from either branch"));

        Assert.Null(Resolver(isView: false).Resolve(site.Scan, site.Consumer, site.StackLength - 3, []));
    }

    [Fact]
    public void ResolvesNothingForAnOperandThatIsNoAddress()
    {
        var site = Site(Copy("constant through a conversion"));
        var chain = new List<int>();

        Assert.Null(Resolver(isView: false).Resolve(site.Scan, site.Consumer, site.StackLength - 1, chain));
        Assert.Single(chain);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new CopyAddressResolver(null!, new FakeTemporaries(null)));
        Assert.Throws<ArgumentNullException>(() => new CopyAddressResolver(new FakeViews(false), null!));
    }

    private static CopyAddressResolver Resolver(bool isView, FakeTemporaries? temporaries = null) =>
        new(new FakeViews(isView), temporaries ?? new FakeTemporaries(null));

    private sealed class FakeViews(bool isView) : IUnsafeViewClassifier
    {
        public bool IsView(CilInstruction instruction) => isView;
    }
}
