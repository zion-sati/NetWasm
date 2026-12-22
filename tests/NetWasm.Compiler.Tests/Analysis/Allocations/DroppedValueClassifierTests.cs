// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static UnusedAllocationFixtures;

// Which instructions' unused results can be dropped, and how many values they consume, over fakes of the metadata it reads.
public sealed class DroppedValueClassifierTests
{
    private readonly World _world = new();
    private readonly PureConstructors _pure = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new DroppedValueClassifier(
            missing == 0 ? null! : _world, missing == 1 ? null! : _world, missing == 2 ? null! : _pure));

    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadArgument)]
    [InlineData(CilOperation.LoadInt32)]
    [InlineData(CilOperation.LoadInt64)]
    [InlineData(CilOperation.LoadFloat32)]
    [InlineData(CilOperation.LoadFloat64)]
    [InlineData(CilOperation.LoadVector128)]
    [InlineData(CilOperation.LoadNull)]
    [InlineData(CilOperation.Duplicate)]
    public void AValuePushDropsNothing(CilOperation push) => Assert.Equal(0, Classifier().Classify(I(push)));

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.Add)]
    [InlineData(CilOperation.StoreLocal)]
    public void AnythingWithAnEffectOfItsOwnIsNotDropped(CilOperation operation) =>
        Assert.Null(Classifier().Classify(I(operation)));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AnAllocationOfAPureConstructorDropsItsArguments(int arguments)
    {
        var constructor = Constructor(2, Owner, arguments);
        _pure.Pure.Add(constructor);

        Assert.Equal(arguments, Classifier().Classify(New(constructor)));
    }

    [Fact]
    public void AnAllocationOfAnImpureConstructorStays()
    {
        var constructor = Constructor(2, Owner, 0);

        Assert.Null(Classifier().Classify(New(constructor)));
        Assert.Equal([constructor], _pure.Asked);
    }

    [Fact]
    public void AnAllocationOfAValueTypeStays()
    {
        var constructor = Constructor(2, Value, 0);
        _pure.Pure.Add(constructor);

        Assert.Null(Classifier().Classify(New(constructor)));
    }

    [Fact]
    public void AnAllocationTakingMoreThanTwoArgumentsStays()
    {
        var constructor = Constructor(2, Owner, 3);
        _pure.Pure.Add(constructor);

        Assert.Null(Classifier().Classify(New(constructor)));
    }

    // A finalizer could observe the object: it must still be allocated.
    [Fact]
    public void AnAllocationOfATypeWithAFinalizerStays()
    {
        var constructor = Constructor(2, Owner, 0);
        _pure.Pure.Add(constructor);
        _world.Finalizable = true;

        Assert.Null(Classifier().Classify(New(constructor)));
        Assert.Equal([Owner], _world.FinalizerAsked);
    }

    [Fact]
    public void AnAllocationOfAnUnresolvedConstructorStays() =>
        Assert.Null(Classifier().Classify(I(CilOperation.NewObject, new CilOperand.Index(0))));

    private DroppedValueClassifier Classifier() => new(_world, _world, _pure);

    private static CilInstruction New(MethodInstanceModel constructor) =>
        I(CilOperation.NewObject, new CilOperand.MethodInstance(constructor));

    private sealed class World : ICalledMethodResolver, IFinalizerResolver
    {
        public bool Finalizable { get; set; }

        public List<CliTypeIdentity> FinalizerAsked { get; } = [];

        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;

        public MethodInstanceModel? Resolve(CliTypeIdentity allocatedType)
        {
            FinalizerAsked.Add(allocatedType);
            return Finalizable ? ObjectConstructor : null;
        }
    }

    private sealed class PureConstructors : IPureConstructorClassifier
    {
        public HashSet<MethodInstanceModel> Pure { get; } = [];

        public List<MethodInstanceModel> Asked { get; } = [];

        public bool Classify(MethodInstanceModel constructor)
        {
            Asked.Add(constructor);
            return Pure.Contains(constructor);
        }
    }
}
