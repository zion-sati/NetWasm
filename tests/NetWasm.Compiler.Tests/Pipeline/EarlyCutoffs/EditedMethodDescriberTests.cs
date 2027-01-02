// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EditedMethodDescriberTests
{
    [Theory]
    [InlineData("this edit")]
    [InlineData("the edit of A", "A")]
    [InlineData("the edit of A and B", "A", "B")]
    [InlineData("the edit of A and 2 other methods", "A", "B", "C")]
    // A method and its lambdas are one method of the sources.
    [InlineData("the edit of A", "A", "A", "A")]
    public void NamesTheMethodsOfTheSources(string expected, params string[] names)
    {
        var next = new Queue<string>(names);
        var describer = new EditedMethodDescriber(EmissionFixtures.Fake<ISourceMethodNamer>((_, _) => next.Dequeue()));

        Assert.Equal(expected, describer.Describe([.. names.Select(static (_, index) => EditedMethodFixtures.Method(0x06000001 + index).Definition.Key)],
            EditedMethodFixtures.Metadata()));
        Assert.Empty(next);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var describer = new EditedMethodDescriber(new SourceMethodNamer());

        Assert.Throws<ArgumentNullException>("names", () => new EditedMethodDescriber(null!));
        Assert.Throws<ArgumentNullException>("edited", () => describer.Describe(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => describer.Describe([], null!));
    }
}
