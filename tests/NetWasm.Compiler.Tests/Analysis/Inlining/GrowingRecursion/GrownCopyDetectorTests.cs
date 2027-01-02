// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.GenericCycles.CycleFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.GrowingRecursion;

// A method of Box<T>, copied for Box<int> and called again for Box<Box<int>>.
public sealed class GrownCopyDetectorTests
{
    private static readonly MethodDefinitionModel Depth = Definition(1, "Depth");
    private static readonly MethodInstanceModel Copy = Instance(Depth, Box(Int));
    private static readonly MethodInstanceModel Grown = Instance(Depth, Box(Box(Int)));
    private static readonly MethodInstanceModel Between = Instance(Definition(2, "Make"), Int);
    private static readonly MethodInstanceModel Outside = Instance(Definition(3, "Outside"), Int);

    private static GrownCopyDetector Detector(params MethodInstanceModel[] builders) =>
        new(new InstantiationGrowthDetector(), new Builders(builders));

    [Fact]
    public void ACopyWhoseOwnCodeBuildsTheLargerTypeGrows()
    {
        Assert.True(Detector(Copy).Detect(Grown, Copy, InlineChain.Of(Copy, null)));
        Assert.True(Detector(Copy).Detect(Grown, Copy, null));
    }

    // As where the method calls a helper that makes the object.
    [Fact]
    public void SoDoesOneThatReachesTheCodeThatBuildsIt() =>
        Assert.True(Detector(Between).Detect(Grown, Copy, InlineChain.Of(Between, InlineChain.Of(Copy, null))));

    // The types a query is made with grow inwards too, but nothing between the copy and the call writes them.
    [Fact]
    public void ALargerTypeThatOtherCodeMadeDoesNot()
    {
        Assert.False(Detector().Detect(Grown, Copy, InlineChain.Of(Between, InlineChain.Of(Copy, null))));
        Assert.False(Detector(Outside).Detect(Grown, Copy, InlineChain.Of(Between, InlineChain.Of(Copy, InlineChain.Of(Outside, null)))));
        Assert.False(Detector().Detect(Grown, Copy, new InlineChain("Named alone", null)));
    }

    [Fact]
    public void ATypeThatDoesNotGrowOrAnotherMethodDoesNot()
    {
        Assert.False(Detector(Copy, Grown).Detect(Copy, Grown, InlineChain.Of(Grown, null)));
        Assert.False(Detector(Copy).Detect(Copy, Copy, InlineChain.Of(Copy, null)));
        Assert.False(Detector(Copy).Detect(Instance(Definition(2, "Make"), Box(Box(Int))), Copy, InlineChain.Of(Copy, null)));
    }

    [Fact]
    public void AMethodsOwnTypeArgumentsCount()
    {
        var copy = Instance(Depth, Int, Int);

        Assert.True(Detector(copy).Detect(Instance(Depth, Int, Box(Int)), copy, null));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new GrownCopyDetector(null!, new Builders([])));
        Assert.Throws<ArgumentNullException>(() => new GrownCopyDetector(new InstantiationGrowthDetector(), null!));
        Assert.Throws<ArgumentNullException>(() => Detector().Detect(null!, Copy, null));
        Assert.Throws<ArgumentNullException>(() => Detector().Detect(Grown, null!, null));
    }

    // The methods given build every method called.
    private sealed class Builders(MethodInstanceModel[] builders) : IBuiltDefinitionReader
    {
        public BuiltDefinitions Read(MethodInstanceModel method) => new(
            ImmutableHashSet<CliTypeIdentity>.Empty,
            builders.Contains(method) ? [Depth.Key] : ImmutableHashSet<EntityKey>.Empty, []);
    }
}
