// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores.ExactArrayFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores;

// An array's elements have their static type as their actual one when it is string or a sealed class; a Func<string>[] is a
// Func<object>[] too.
public sealed class ExactElementTypeProverTests
{
    private readonly FixtureTypes _types = new();
    private readonly Dictionary<CliTypeIdentity, bool> _cache = [];

    public static TheoryData<string, CliTypeIdentity, bool> Shapes => new()
    {
        { "an array of string", Of(StringType), true },
        { "an array of a sealed class", Of(SealedClass), true },
        { "an array of an open class", Of(OpenClass), false },
        { "an array of an interface", Of(InterfaceType), false },
        { "an array of a sealed generic instance", Of(SealedBoxType), true },
        { "an array of an open generic instance", Of(OpenBoxType), false },
        { "an array of a delegate of references", Of(MakeOfString), false },
        { "an array of a delegate of numbers", Of(MakeOfInt32), true },
        { "an array of object", Of(ObjectType), false },
        { "an array of a value type", Of(Int32Type), false },
        { "no array", ObjectType, false },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ProvesTheArraysWhoseElementsAreOfTheirExactType(string shape, CliTypeIdentity type, bool expected)
    {
        Assert.True(expected == new ExactElementTypeProver(new SoleRuntimeTypeClassifier(_types)).Prove(type, _cache), shape);
    }

    [Fact]
    public void ResolvesEachClassOnceAndKeepsWhatItFound()
    {
        var prover = new ExactElementTypeProver(new SoleRuntimeTypeClassifier(_types));

        Assert.True(prover.Prove(Of(SealedClass), _cache));
        Assert.True(prover.Prove(Of(SealedClass), _cache));

        Assert.Single(_types.Resolved);
        Assert.True(_cache[SealedClass]);
    }

    [Fact]
    public void ReadsAClassAlreadyInTheCacheWithoutResolvingIt()
    {
        _cache[SealedClass] = false;

        Assert.False(new ExactElementTypeProver(new SoleRuntimeTypeClassifier(_types)).Prove(Of(SealedClass), _cache));
        Assert.Empty(_types.Resolved);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var prover = new ExactElementTypeProver(new SoleRuntimeTypeClassifier(_types));

        Assert.Throws<ArgumentNullException>(() => new ExactElementTypeProver(null!));
        Assert.Throws<ArgumentNullException>(() => prover.Prove(null!, _cache));
        Assert.Throws<ArgumentNullException>(() => prover.Prove(Of(StringType), null!));
    }
}
