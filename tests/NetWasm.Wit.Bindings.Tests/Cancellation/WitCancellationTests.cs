// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Wit.Bindings.Tests.Cancellation;

public sealed class WitCancellationTests
{
    [Fact]
    public void AnUncancellableImportOnlyAwaitsItsSubtask()
    {
        var imports = new UncancellableWitImports();
        Assert.Null(imports.Sent);
        Assert.Equal("uint value", imports.AddParameter("uint value", "token"));
        Assert.Empty(imports.Begin(null, "token"));
        Assert.Equal("await CanonicalAbi.AwaitSubtask(__Run(__p0))", imports.Await("__Run(__p0)", null, "token"));
    }

    [Theory]
    [InlineData("", "global::System.Threading.CancellationToken token")]
    [InlineData("uint value", "uint value, global::System.Threading.CancellationToken token")]
    public void ACancellableImportTakesAToken(string parameters, string expected)
    {
        var imports = new CancellableWitImports();
        Assert.Equal(expected, imports.AddParameter(parameters, "token"));
        Assert.Throws<ArgumentNullException>(() => imports.AddParameter(null!, "token"));
        Assert.Equal(["token.ThrowIfCancellationRequested();"], imports.Begin(null, "token"));
        Assert.Equal("await CanonicalAbi.AwaitSubtask(__Run(), null, token)", imports.Await("__Run()", null, "token"));
    }

    // The callee may never take the arguments of a call that is cancelled.
    [Fact]
    public void ACancellableImportKeepsTheHandlesItSends()
    {
        var imports = new CancellableWitImports();
        Assert.Equal(
            ["token.ThrowIfCancellationRequested();", "var __sent = new WitSentHandles();"],
            imports.Begin(imports.Sent, "token"));
        Assert.Equal(
            "await CanonicalAbi.AwaitSubtask(__Run(a), __sent, token)", imports.Await("__Run(a)", imports.Sent, "token"));
    }

    [Theory]
    [InlineData(CanonicalAbiTypeKind.OwnedResource, true)]
    [InlineData(CanonicalAbiTypeKind.Stream, true)]
    [InlineData(CanonicalAbiTypeKind.Future, true)]
    [InlineData(CanonicalAbiTypeKind.BorrowedResource, false)]
    [InlineData(CanonicalAbiTypeKind.Text, false)]
    public void AHandleIsFoundWhereverItsTypeNestsIt(CanonicalAbiTypeKind kind, bool sent)
    {
        var finder = new WitSentHandleFinder();
        var part = Type(kind);
        Assert.Equal(sent, finder.Finds(part));
        Assert.Equal(sent, finder.Finds(Type(CanonicalAbiTypeKind.List) with { ElementType = part }));
        Assert.Equal(sent, finder.Finds(Type(CanonicalAbiTypeKind.Record) with
        {
            Fields = [new("number", Type(CanonicalAbiTypeKind.U32)), new("part", part)],
        }));
        Assert.Equal(sent, finder.Finds(Type(CanonicalAbiTypeKind.Variant) with
        {
            Cases = [new("none", null), new("some", part)],
        }));
        Assert.Equal(sent, finder.Finds(Type(CanonicalAbiTypeKind.Result) with { SuccessType = part }));
        Assert.Equal(sent, finder.Finds(Type(CanonicalAbiTypeKind.Result) with { ErrorType = part }));
        Assert.Throws<ArgumentNullException>(() => finder.Finds(null!));
    }

    [Theory]
    [InlineData(null, false, "exports")]
    [InlineData(null, true, "exports")]
    [InlineData("sent", false, "exports")]
    [InlineData("sent", true, "exports, sent")]
    public void OnlyATypeThatSendsHandlesIsGivenWhatKeepsThem(string? sent, bool sendsHandles, string arguments)
    {
        Assert.Equal(arguments, new WitLoweringScope("exports", sent).Arguments(sendsHandles));
        Assert.Equal(sendsHandles, WitLoweringScope.Parameters(sendsHandles).Contains("WitSentHandles", StringComparison.Ordinal));
    }

    private static CanonicalAbiType Type(CanonicalAbiTypeKind kind) => new(kind, CliTypeIdentity.FromStackKind(CliValueKind.Unknown));
}
