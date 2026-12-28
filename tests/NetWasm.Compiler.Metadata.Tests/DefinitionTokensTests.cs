// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class DefinitionTokensTests
{
    [Fact]
    public void AnImagesOwnTokensAreItsRows()
    {
        var tokens = DefinitionTokens.Image;

        Assert.Equal(0x06000003, tokens.Of(MetadataTokens.MethodDefinitionHandle(3)));
        Assert.Equal(0x06000003, tokens.OfImage(0x06000003));
        Assert.Equal(0x06000003, tokens.InImage(0x06000003));
        Assert.Equal(MetadataTokens.MethodDefinitionHandle(3), (MethodDefinitionHandle)tokens.Handle(0x06000003));
    }

    [Fact]
    public void AMovedDefinitionKeepsItsToken()
    {
        var tokens = new DefinitionTokens(new Dictionary<int, int> { [0x06000001] = 0x06000009, [0x06000002] = 0x06000001 });

        Assert.Equal(0x06000009, tokens.Of(MetadataTokens.MethodDefinitionHandle(1)));
        Assert.Equal(0x06000001, tokens.OfImage(0x06000002));
        Assert.Equal(MetadataTokens.MethodDefinitionHandle(2), (MethodDefinitionHandle)tokens.Handle(0x06000001));
        Assert.Equal(0x06000001, tokens.InImage(0x06000009));
    }

    // A reference, a specification or a string is named by the image alone.
    [Theory]
    [InlineData(0x01000001)]
    [InlineData(0x0A000001)]
    [InlineData(0x1B000001)]
    [InlineData(0x2B000001)]
    [InlineData(0x70000001)]
    public void WhatIsNoDefinitionHasTheImagesToken(int token)
    {
        var tokens = new DefinitionTokens(new Dictionary<int, int>());

        Assert.Equal((token, token), (tokens.OfImage(token), tokens.InImage(token)));
    }

    // Falling back to the row would name another definition.
    [Theory]
    [InlineData(0x02000001)]
    [InlineData(0x04000001)]
    [InlineData(0x06000001)]
    [InlineData(0x14000001)]
    [InlineData(0x17000001)]
    public void ADefinitionLeftOutIsAnError(int token)
    {
        var tokens = new DefinitionTokens(new Dictionary<int, int>());

        Assert.Throws<ArgumentException>(nameof(token), () => tokens.OfImage(token));
        Assert.Throws<ArgumentException>(nameof(token), () => tokens.InImage(token));
    }

    [Fact]
    public void ItsTokensAreRequired() => Assert.Throws<ArgumentNullException>("byImageToken", () => new DefinitionTokens(null!));

    [Fact]
    public void TokensAreEqualThatNameTheSame()
    {
        static DefinitionTokens Tokens(params (int Image, int Token)[] tokens) => new(tokens.ToDictionary(static token => token.Image, static token => token.Token));
        var tokens = Tokens((0x06000001, 0x06000002), (0x06000002, 0x06000001));

        Assert.Equal(tokens, Tokens((0x06000002, 0x06000001), (0x06000001, 0x06000002)));
        Assert.Equal(tokens.GetHashCode(), Tokens((0x06000002, 0x06000001), (0x06000001, 0x06000002)).GetHashCode());
        Assert.NotEqual(tokens, Tokens((0x06000001, 0x06000001), (0x06000002, 0x06000002)));
        Assert.NotEqual(tokens, Tokens((0x06000001, 0x06000002)));
        Assert.NotEqual(tokens, Tokens((0x06000001, 0x06000002), (0x06000003, 0x06000001)));
        Assert.NotEqual(tokens, DefinitionTokens.Image);
        Assert.NotEqual(DefinitionTokens.Image, tokens);
        Assert.False(tokens.Equals(null));
        Assert.Equal(0, DefinitionTokens.Image.GetHashCode());
    }
}
