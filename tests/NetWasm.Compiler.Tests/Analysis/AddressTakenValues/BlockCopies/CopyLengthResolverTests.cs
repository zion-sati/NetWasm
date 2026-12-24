// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies.BlockCopyFixtures;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies;

// A copy's length: a constant or a size behind unchecked conversions and temporaries, with every instruction it passed
// through in the chain; anything else, or a value two paths produce, is no length.
public sealed class CopyLengthResolverTests
{
    [Theory]
    [InlineData("sizeof through converted addresses", null, "Big", "4")]
    [InlineData("constant through a conversion", 8, null, "3,2")]
    [InlineData("constant through an unchecked conversion", 8, null, "3,2")]
    [InlineData("Unsafe.SizeOf", null, "Big", "2")]
    public void ResolvesAConstantOrASize(string shape, int? value, string? type, string chain)
    {
        var site = Site(Copy(shape));
        var found = new List<int>();

        var length = Resolver(null).Resolve(site.Scan, site.Consumer, site.StackLength - 1, found);

        Assert.Equal(new CopyLength(value, type is null ? null : Big), length);
        Assert.Equal(chain.Split(',').Select(int.Parse), found);
    }

    [Theory]
    [InlineData("Unsafe.SizeOf without its type")]
    [InlineData("length a localloc's address")]
    [InlineData("length from either branch")]
    [InlineData("length duplicated")]
    public void ResolvesNothingForAnOperandThatIsNoLength(string shape)
    {
        var site = Site(Copy(shape));
        var found = new List<int>();

        Assert.Null(Resolver(null).Resolve(site.Scan, site.Consumer, site.StackLength - 1, found));
        Assert.Empty(found);
    }

    [Fact]
    public void AConversionOfAValueTwoPathsProduceResolvesNothing()
    {
        var site = Site(Copy("converted length from either branch"));
        var found = new List<int>();

        Assert.Null(Resolver(null).Resolve(site.Scan, site.Consumer, site.StackLength - 1, found));
        Assert.Single(found);
    }

    [Fact]
    public void ACheckedConversionIsNoLength()
    {
        var site = Site(Body([Int64Local, Int64Local, Int32Local], code => Addresses(code)
            .Op(CilOperation.LoadInt32, 8).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(32, true, true, false, false))
            .Op(CilOperation.CopyBlock).Return()));
        var found = new List<int>();

        Assert.Null(Resolver(null).Resolve(site.Scan, site.Consumer, site.StackLength - 1, found));
        Assert.Empty(found);
    }

    [Theory]
    [InlineData("SizeOf", false, true)]
    [InlineData("Other", true, true)]
    [InlineData("SizeOf", true, false)]
    public void OnlyUnsafeSizeOfIsASize(string name, bool ownedByUnsafe, bool isStatic)
    {
        // An instance method takes the receiver first.
        var site = Site(Body([Big, Big, Int32Local], code => (isStatic ? Addresses(code) : Addresses(code).Op(CilOperation.LoadNull))
            .Op(CilOperation.Call, Called(name, ownedByUnsafe ? UnsafeType : Big, isStatic)).Op(CilOperation.CopyBlock).Return()));
        var found = new List<int>();

        Assert.Null(Resolver(null).Resolve(site.Scan, site.Consumer, site.StackLength - 1, found));
        Assert.Empty(found);
    }

    [Fact]
    public void ContinuesFromTheProducerATemporaryResolvesTo()
    {
        var site = Site(Copy("length through a temporary"));
        var found = new List<int>();
        var temporaries = new FakeTemporaries(0);

        var length = Resolver(temporaries).Resolve(site.Scan, site.Consumer, site.StackLength - 1, found);

        Assert.Equal(new CopyLength(8, null), length);
        Assert.Equal([0], found);
        Assert.Equal([4], temporaries.Loads);
    }

    [Fact]
    public void ResolvesNothingForATemporaryItCannotResolve()
    {
        var site = Site(Copy("length through a temporary"));

        Assert.Null(Resolver(new FakeTemporaries(null)).Resolve(site.Scan, site.Consumer, site.StackLength - 1, []));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new CopyLengthResolver(null!, new FakeTemporaries(null)));
        Assert.Throws<ArgumentNullException>(() => new CopyLengthResolver(new OperandCalledMethodResolver(), null!));
    }

    private static CopyLengthResolver Resolver(FakeTemporaries? temporaries) =>
        new(new OperandCalledMethodResolver(), temporaries ?? new FakeTemporaries(null));

    // A method that returns an int and takes one type argument: Unsafe.SizeOf's shape.
    private static CilOperand.MethodInstance Called(string name, CliTypeIdentity owner, bool isStatic)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000012), new(Assembly, 0x02000020), name, isStatic, signature, 1)
        {
            GenericArity = 1,
        };
        return new(new MethodInstanceModel(definition, owner, [Big], signature));
    }
}
