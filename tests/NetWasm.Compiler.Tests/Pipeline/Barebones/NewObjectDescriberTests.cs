// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.Barebones;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class NewObjectDescriberTests
{
    private readonly NewObjectDescriber _describer = new();

    // C# names the classes it makes for a lambda, an iterator and an async method so that no source can name them.
    [Theory]
    [InlineData("Node", null)]
    [InlineData("Tree+Node", null)]
    [InlineData("Handler", "a delegate (a lambda or method group)")]
    [InlineData("Entry+<>c__DisplayClass3_0", "a closure (the variables a lambda captures)")]
    [InlineData("Entry+<>c", "a lambda's object")]
    [InlineData("Entry+<Count>d__1", "an iterator or async method's object")]
    public void AnObjectCSharpMakesUnaskedIsNamed(string type, string? description)
    {
        Assert.Equal(description, _describer.Describe(BarebonesFixtures.Class(type), BarebonesFixtures.Program()));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("type", () => _describer.Describe(null!, BarebonesFixtures.Program()));
        Assert.Throws<ArgumentNullException>("program", () => _describer.Describe(BarebonesFixtures.Class("Node"), null!));
    }
}
