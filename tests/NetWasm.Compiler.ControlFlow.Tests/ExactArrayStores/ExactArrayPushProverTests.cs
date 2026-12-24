// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores.ExactArrayFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores;

// What an instruction pushes is an array of exact elements when it is a newarr, or a load of a local, an argument or a
// field whose type the element prover accepts.
public sealed class ExactArrayPushProverTests
{
    private readonly Elements _elements = new();
    private readonly Dictionary<CliTypeIdentity, bool> _cache = [];
    private readonly ImmutableArray<CliTypeIdentity> _locals = [Of(StringType), Of(ObjectType)];

    [Fact]
    public void ANewArrayIsExactWithoutAskingTheElementProver()
    {
        Assert.True(Prover().Prove(At(0, CilOperation.NewArray), _locals, Arguments, _cache));
        Assert.Empty(_elements.Asked);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALocalIsExactWhenItsTypeIs(bool exact)
    {
        _elements.Answer = exact;

        var proved = Prover().Prove(At(0, CilOperation.LoadLocal, new CilOperand.Index(1)), _locals, Arguments, _cache);

        Assert.Equal(exact, proved);
        Assert.Equal([Of(ObjectType)], _elements.Asked);
        Assert.Same(_cache, _elements.Cache);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnArgumentIsExactWhenItsTypeIs(bool exact)
    {
        _elements.Answer = exact;

        var proved = Prover().Prove(At(0, CilOperation.LoadArgument, new CilOperand.Index(2)), _locals, Arguments, _cache);

        Assert.Equal(exact, proved);
        Assert.Equal([Of(SealedClass)], _elements.Asked);
    }

    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.LoadStaticField)]
    public void AFieldTheDecoderResolvedIsReadByItsType(CilOperation operation)
    {
        _elements.Answer = true;

        Assert.True(Prover().Prove(At(0, operation, Resolved(OpenClass)), _locals, Arguments, _cache));
        Assert.Equal([Of(OpenClass)], _elements.Asked);
    }

    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.LoadStaticField)]
    public void AFieldTheDecoderLeftItsKeyOfIsReadByItsDeclaredType(CilOperation operation)
    {
        _elements.Answer = true;

        Assert.True(Prover().Prove(At(0, operation, Field(StringsField)), _locals, Arguments, _cache));
        Assert.Equal([Of(StringType)], _elements.Asked);
    }

    [Fact]
    public void AFieldLoadWithoutAFieldFailsLoudly()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            Prover().Prove(At(5, CilOperation.LoadField), _locals, Arguments, _cache));

        Assert.Contains("at 5", error.Message, StringComparison.Ordinal);
        Assert.Empty(_elements.Asked);
    }

    [Theory]
    [InlineData(CilOperation.Nop)]
    [InlineData(CilOperation.LoadNull)]
    [InlineData(CilOperation.Duplicate)]
    public void NothingElseIsAnExactArray(CilOperation operation)
    {
        _elements.Answer = true;

        Assert.False(Prover().Prove(At(0, operation), _locals, Arguments, _cache));
        Assert.Empty(_elements.Asked);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var prover = Prover();
        var instruction = At(0, CilOperation.NewArray);

        Assert.Throws<ArgumentNullException>(() => new ExactArrayPushProver(null!, _elements));
        Assert.Throws<ArgumentNullException>(() => new ExactArrayPushProver(new FixtureFields(), null!));
        Assert.Throws<ArgumentNullException>(() => prover.Prove(null!, _locals, Arguments, _cache));
        Assert.Throws<ArgumentNullException>(() => prover.Prove(instruction, _locals, null!, _cache));
        Assert.Throws<ArgumentNullException>(() => prover.Prove(instruction, _locals, Arguments, null!));
    }

    private static CliTypeIdentity Arguments(int index) => index == 2 ? Of(SealedClass) : Of(ObjectType);

    private ExactArrayPushProver Prover() => new(new FixtureFields(), _elements);

    private sealed class Elements : IExactElementTypeProver
    {
        public bool Answer { get; set; }

        public List<CliTypeIdentity> Asked { get; } = [];

        public Dictionary<CliTypeIdentity, bool>? Cache { get; private set; }

        public bool Prove(CliTypeIdentity type, Dictionary<CliTypeIdentity, bool> sealedClasses)
        {
            Asked.Add(type);
            Cache = sealedClasses;
            return Answer;
        }
    }
}
