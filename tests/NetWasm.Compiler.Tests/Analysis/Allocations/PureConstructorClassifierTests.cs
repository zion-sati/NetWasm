// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static UnusedAllocationFixtures;

// Whether a constructor only initializes the new object, over the metadata it reads.
public sealed class PureConstructorClassifierTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ConstructorRejectsMissingDependency(int missing)
    {
        var world = new AllocationWorld([]);

        Assert.Throws<ArgumentNullException>(() => new PureConstructorClassifier(
            missing == 0 ? null! : world, missing == 1 ? null! : world, missing == 2 ? null! : world,
            missing == 3 ? null! : world));
    }

    [Fact]
    public void RejectsAMissingConstructor() =>
        Assert.Throws<ArgumentNullException>(() => Classifier([]).Classify(null!));

    [Fact]
    public void AConstructorOnlyChainingToObjectIsPure()
    {
        var constructor = Constructor(2, Owner, 0);

        Assert.True(Classifier(Constructs(constructor, Chain(), 0)).Classify(constructor));
    }

    [Fact]
    public void TheObjectConstructorItselfIsPure() =>
        Assert.True(Classifier([]).Classify(ObjectConstructor));

    [Fact]
    public void NopsAreIgnored()
    {
        var constructor = Constructor(2, Owner, 0);

        Assert.True(Classifier(Constructs(constructor, [I(CilOperation.Nop), .. Chain(), I(CilOperation.Nop)], 0)).Classify(constructor));
    }

    // Stores of arguments and constants into the new object.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void ConstructorsThatOnlyStoreIntoTheNewObjectArePure(int kind)
    {
        var constructor = Constructor(2, Owner, 1);
        var store = kind switch
        {
            0 => new[] { Arg(0), Arg(1) },
            1 => [Arg(0), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(7))],
            2 => [Arg(0), I(CilOperation.LoadInt64, new CilOperand.ConstantI8(7))],
            3 => [Arg(0), I(CilOperation.LoadFloat32, new CilOperand.ConstantF4(7))],
            4 => [Arg(0), I(CilOperation.LoadFloat64, new CilOperand.ConstantF8(7))],
            _ => [Arg(0), I(CilOperation.LoadNull)],
        };

        Assert.True(Classifier(Constructs(constructor, [.. Chain(), .. store, I(CilOperation.StoreField, Field)], 1)).Classify(constructor));
    }

    [Fact]
    public void AChainOfConstructorsIsPureWhenEveryOneIs()
    {
        var constructor = Constructor(2, Owner, 0);
        var baseConstructor = Constructor(3, Owner, 0);

        Assert.True(Classifier([.. Constructs(constructor, Chain(baseConstructor), 0), .. Constructs(baseConstructor, Chain(), 0)]).Classify(constructor));
    }

    // Each constructor chains to the next, and the object constructor ends the chain: seven are pure, eight are too deep.
    [Theory]
    [InlineData(7, true)]
    [InlineData(8, false)]
    public void AChainBeyondTheDepthLimitIsNotPure(int length, bool pure)
    {
        var constructors = Enumerable.Range(0, length).SelectMany(depth =>
            Constructs(Constructor(10 + depth, Owner, 0), depth == length - 1 ? Chain() : Chain(Constructor(11 + depth, Owner, 0)), 0)).ToImmutableArray();

        Assert.Equal(pure, Classifier(constructors).Classify(Constructor(10, Owner, 0)));
    }

    // A getter's constant is stored, or passed to the base constructor, as one written in its place is.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void ACallOfAConstantGetterIsAConstant(bool passed, bool constant)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var getter = new MethodInstanceModel(
            new(new(Assembly, 0x06000004), new(Assembly, 0x02000001), "get_Answer", true, signature, 1), Static, [], signature);
        var call = I(CilOperation.Call, new CilOperand.MethodInstance(getter));
        var constructor = Constructor(2, Owner, 0);
        var baseConstructor = Constructor(3, ObjectType, 1);
        var world = new AllocationWorld([
            .. Constructs(constructor, passed
                ? [Arg(0), call, I(CilOperation.Call, new CilOperand.MethodInstance(baseConstructor))]
                : [.. Chain(), Arg(0), call, I(CilOperation.StoreField, Field)], 0),
            .. Constructs(baseConstructor, Chain(), 1)])
        {
            Getters = constant ? [getter.Definition.Key] : [],
        };

        Assert.Equal(constant, new PureConstructorClassifier(world, world, world, world).Classify(constructor));
    }

    // A static store, a call that is not a constructor, a store of the new object into itself, a branch, a value left behind,
    // a constructor that never returns, a protected region and a call of no method.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void ConstructorsWithAnEffectOfTheirOwnAreNotPure(int shape)
    {
        var constructor = Constructor(2, Owner, 0);
        var other = Constructor(3, Static, 0);
        var helper = new MethodInstanceModel(other.Definition with { Name = "Helper", IsStatic = true }, Static, [], other.Signature);
        ImmutableArray<CilInstruction> body = shape switch
        {
            0 => [.. Chain(), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(CilOperation.StoreStaticField, Field)],
            1 => [.. Chain(), I(CilOperation.Call, new CilOperand.MethodInstance(helper))],
            2 => [.. Chain(), Arg(0), Arg(0), I(CilOperation.StoreField, Field)],
            3 => [.. Chain(), I(CilOperation.Branch, new CilOperand.BranchTarget(9))],
            4 => [.. Chain(), Arg(0)],
            7 => [.. Chain(), I(CilOperation.Call)],
            _ => Chain(),
        };

        Assert.False(Classifier(Constructs(constructor, body, 0, regions: shape == 6, returns: shape != 5)).Classify(constructor));
    }

    [Fact]
    public void AStoreWithNothingToStoreIsNotPure()
    {
        var constructor = Constructor(2, Owner, 0);

        Assert.False(Classifier(Constructs(constructor, [.. Chain(), Arg(0), I(CilOperation.StoreField, Field)], 0)).Classify(constructor));
    }

    [Fact]
    public void AConstructorWithoutABodyIsNotPure() =>
        Assert.False(Classifier([]).Classify(Constructor(2, Owner, 0, body: false)));

    [Fact]
    public void AStringConstructorIsAPlaceholderForTheCompilersConstruction()
    {
        var constructor = Constructor(2, CliTypeIdentity.Named(Assembly, "System", "String", false), 0);

        Assert.False(Classifier(Constructs(constructor, Chain(), 0)).Classify(constructor));
    }

    // Creating an object of a type with an explicit static constructor runs it, so the allocation is not pure, whether the
    // constructor or the base constructor it chains to starts it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AConstructorThatInitializesItsTypeIsNotPure(bool throughBase)
    {
        var baseConstructor = Constructor(31, Owner, 0);
        var constructor = Constructor(30, Owner, 0);
        var world = new AllocationWorld([
            .. Constructs(constructor, Chain(throughBase ? baseConstructor : null), 0),
            .. Constructs(baseConstructor, Chain(), 0)])
        {
            Initializing = [(throughBase ? baseConstructor : constructor).Definition.Key],
        };

        Assert.False(new PureConstructorClassifier(world, world, world, world).Classify(constructor));
    }

    // The chained constructor is passed another object, or the new object as an argument, or too few arguments.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AChainedConstructorMustReceiveTheNewObjectAndPlainArguments(int shape)
    {
        var chained = Constructor(3, ObjectType, 1);
        ImmutableArray<CilInstruction> call = shape switch
        {
            0 => [Arg(1), Arg(1), I(CilOperation.Call, new CilOperand.MethodInstance(chained))],
            1 => [Arg(0), Arg(0), I(CilOperation.Call, new CilOperand.MethodInstance(chained))],
            _ => [Arg(0), I(CilOperation.Call, new CilOperand.MethodInstance(chained))],
        };
        var constructor = Constructor(2, Owner, 1);

        Assert.False(Classifier([.. Constructs(constructor, call, 1), .. Constructs(chained, Chain(), 1)]).Classify(constructor));
    }

    [Fact]
    public void AnImpureBaseConstructorMakesTheChainImpure()
    {
        var constructor = Constructor(2, Owner, 0);
        var baseConstructor = Constructor(3, Owner, 0);

        Assert.False(Classifier([
            .. Constructs(constructor, Chain(baseConstructor), 0),
            .. Constructs(baseConstructor, [.. Chain(), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(CilOperation.StoreStaticField, Field)], 0)])
            .Classify(constructor));
    }

    private static PureConstructorClassifier Classifier(ImmutableArray<(MethodInstanceModel Constructor, CilMethodBody Body)> constructors)
    {
        var world = new AllocationWorld(constructors);
        return new(world, world, world, world);
    }
}
