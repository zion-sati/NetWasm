// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests.Worlds;

public sealed class WitWorldSelectorTests
{
    private static readonly WitWorld Main = new(0, "main", "example:test@1.0.0", [], []);
    private readonly WitWorldSelector _worlds = new(new WitWorldSpecifierFormatter());

    [Theory]
    [InlineData(null)]
    [InlineData("main")]
    [InlineData("example:test@1.0.0/main")]
    [InlineData("example:test/main@1.0.0")]
    public void FindsADocumentsWorldByEachOfItsNames(string? requested) =>
        Assert.Same(Main, _worlds.SelectWorld(Document(Main), requested));

    // The formatter writes a keyword escaped; the package's key does not.
    [Theory]
    [InlineData("test:async/y")]
    [InlineData("test:%async/y")]
    public void FindsAWorldWithItsKeywordsEscapedOrNot(string requested)
    {
        var world = new WitWorld(0, "y", "test:async", [], []);

        Assert.Same(world, _worlds.SelectWorld(Document(world), requested));
    }

    [Fact]
    public void NoRequestNeedsExactlyOneWorld()
    {
        Assert.Contains("exactly one world", Failure(Document(), null), StringComparison.Ordinal);
        Assert.Contains("exactly one world", Failure(Document(Main, Main with { Id = 1, Name = "other" }), null), StringComparison.Ordinal);
    }

    // A bare name two packages have needs its package.
    [Fact]
    public void ANameWithNoWorldOrSeveralIsAnError()
    {
        var other = Main with { Id = 1, Package = "other:test@1.0.0" };

        Assert.Contains("WIT world 'missing' was not found or is ambiguous", Failure(Document(Main), "missing"), StringComparison.Ordinal);
        Assert.Contains("WIT world 'main' was not found or is ambiguous", Failure(Document(Main, other), "main"), StringComparison.Ordinal);
        Assert.Same(other, _worlds.SelectWorld(Document(Main, other), "other:test/main@1.0.0"));
    }

    [Fact]
    public void NeedsItsFormatterAndADocument()
    {
        Assert.Throws<ArgumentNullException>(() => new WitWorldSelector(null!));
        Assert.Throws<ArgumentNullException>(() => _worlds.SelectWorld(null!, null));
    }

    private string Failure(WitDocument document, string? requested)
    {
        var failure = Assert.Throws<CompilerException>(() => _worlds.SelectWorld(document, requested));
        Assert.Equal("NW1009", failure.Diagnostic.Id);
        return failure.Diagnostic.Message;
    }

    private static WitDocument Document(params WitWorld[] worlds) => new([], [], [.. worlds], [], "{}");
}
