// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

public sealed class BoxStepTests
{
    private static readonly CliTypeIdentity Open = CliTypeIdentity.GenericParameter(false, 0);

    // The step takes a value it knows the box of, and leaves the others to the step for any value.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ANullableMayBoxToNull(bool nullable, bool applies)
    {
        var walk = Walk();
        Assert.Equal(applies, new BoxStep(new Operands(), new Nullables(nullable), new ChangeableStructClassifier()).Apply(With(CilOperation.Box, Kind), walk));
        Assert.Equal(applies ? ValueSource.Object : ValueSource.Unfollowed, walk.Top.Source);
        Assert.Equal(1, walk.Height);
    }

    [Fact]
    public void ABoxOfAStructThatMayChangeIsToldFromOthers()
    {
        var walk = Walk();
        Assert.True(new BoxStep(new Operands(), new Nullables(false), new Changeable()).Apply(With(CilOperation.Box, Kind), walk));
        Assert.Equal(ValueSource.StructBox, walk.Top.Source);
    }

    [Fact]
    public void ATypeParameterMayBoxToAnything() =>
        Assert.False(new BoxStep(new Operands(), new NullableTypeResolver(), new ChangeableStructClassifier()).Apply(With(CilOperation.Box, Open), Walk()));

    [Fact]
    public void TheInstructionAndTheWalkAreRequired()
    {
        var step = new BoxStep(new Operands(), new NullableTypeResolver(), new ChangeableStructClassifier());
        Assert.Throws<ArgumentNullException>("instruction", () => step.Apply(null!, Walk()));
        Assert.Throws<ArgumentNullException>("walk", () => step.Apply(With(CilOperation.Box, Kind), null!));
    }

    private static ValueWalk Walk()
    {
        var body = Body(Main, [], Op(CilOperation.Return));
        var walk = new ValueWalk(body, new TrackedVariablesFactory(Types(), new ArgumentTypeReader(), TrackedVariables.Allowance).Create(body));
        walk.Enter(0);
        walk.Push(ValueSource.Unfollowed);
        return walk;
    }

    private sealed class Changeable : IChangeableStructClassifier
    {
        public bool Classify(CliTypeIdentity type) => type == Kind;
    }

    private sealed class Nullables(bool nullable) : INullableTypeResolver
    {
        public CliTypeIdentity? Resolve(CliTypeIdentity type) => nullable ? Int : null;
    }
}
