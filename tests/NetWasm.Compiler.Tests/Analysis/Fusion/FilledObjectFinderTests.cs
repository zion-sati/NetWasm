// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

// The object is made at 1, after another value, except where a case says otherwise.
public sealed class FilledObjectFinderTests
{
    private const int Holder = 3;

    private static CilBuilder Made() =>
        new CilBuilder().Op(CilOperation.LoadNull).Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1)));

    private static CilBuilder Held() => Made().Local(CilOperation.StoreLocal, Holder).Local(CilOperation.LoadLocal, Holder);

    private static CilBuilder Store(CilBuilder code) => code.Access(CilOperation.StoreField, First);

    // Without the return that ends the body.
    private static int Find(CilBuilder code)
    {
        var instructions = Body(code.Return()).Instructions;
        return new FilledObjectFinder().Find(instructions, instructions.Length - 2);
    }

    [Fact]
    public void AnObjectNothingWasDoneToIsFound() => Assert.Equal(1, Find(Made()));

    [Fact]
    public void AnObjectFromTheLocalItWentToIsFound()
    {
        Assert.Equal(1, Find(Held()));
        Assert.Equal(3, Find(Made().Local(CilOperation.StoreLocal, Holder).Local(CilOperation.LoadLocal, 4)));
        // An argument's index says nothing about a local's.
        Assert.Equal(3, Find(Made().Local(CilOperation.StoreArgument, Holder).Local(CilOperation.LoadLocal, Holder)));
        Assert.Equal(0, Find(new CilBuilder().Local(CilOperation.LoadLocal, Holder)));
    }

    [Theory]
    [InlineData(CilOperation.LoadArgument)]
    [InlineData(CilOperation.LoadLocal)]
    public void ValuesStoredInItAreSkipped(CilOperation load)
    {
        var copied = Store(Store(Made().Op(CilOperation.Duplicate).Local(load, 0)).Op(CilOperation.Duplicate).Local(load, 1));
        var held = Store(Store(Held().Local(CilOperation.LoadLocal, Holder).Local(load, 0)).Local(CilOperation.LoadLocal, Holder).Local(load, 1));

        Assert.Equal(1, Find(copied));
        Assert.Equal(1, Find(held));
    }

    // The argument of the holder's index is another value.
    [Fact]
    public void AnArgumentIsNotTheObject() =>
        Assert.Equal(1, Find(Store(Held().Local(CilOperation.LoadLocal, Holder).Local(CilOperation.LoadArgument, Holder))));

    // Such an object is reached through itself.
    [Fact]
    public void AStoreOfTheObjectItselfIsNotSkipped()
    {
        Assert.Equal(6, Find(Store(Held().Local(CilOperation.LoadLocal, Holder).Local(CilOperation.LoadLocal, Holder))));
        Assert.Equal(6, Find(Store(Held().Op(CilOperation.Duplicate).Local(CilOperation.LoadLocal, Holder))));
    }

    // The other one may be null, and then the store throws.
    [Fact]
    public void AStoreToAnotherObjectIsNotSkipped()
    {
        Assert.Equal(4, Find(Store(Made().Local(CilOperation.LoadLocal, Holder).Local(CilOperation.LoadArgument, 0))));
        Assert.Equal(6, Find(Store(Held().Local(CilOperation.LoadLocal, 4).Local(CilOperation.LoadArgument, 0))));
        Assert.Equal(4, Find(Store(Made().Local(CilOperation.LoadArgument, Holder).Local(CilOperation.LoadArgument, 0))));
    }

    [Fact]
    public void AStoreOfAComputedValueIsNotSkipped() =>
        Assert.Equal(4, Find(Store(Made().Op(CilOperation.Duplicate).Access(CilOperation.LoadStaticField, First))));

    [Fact]
    public void AnythingElseIsLeft()
    {
        Assert.Equal(0, Find(new CilBuilder().Op(CilOperation.LoadNull)));
        Assert.Throws<ArgumentNullException>(() => new FilledObjectFinder().Find(null!, 0));
    }
}
