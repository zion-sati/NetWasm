// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Catalogs;
using static NetWasm.Compiler.ComponentModel.Tests.Catalogs.WitWorkerFixtures;

namespace NetWasm.Compiler.ComponentModel.Tests.Catalogs;

// The types an application's exports name: each export's parameters, then its result, then its resource.
public sealed class WitWorkerRootReaderTests
{
    private readonly WitWorkerRootReader _reader = new();

    [Fact]
    public void NoExportsNameNoTypes() =>
        Assert.Empty(_reader.Read([]));

    [Fact]
    public void EachExportNamesItsParametersThenItsResultThenItsResourceInOrder()
    {
        var method = Export(new("primitive", "string", null)) with
        {
            Parameters = [new("a", new("defined", null, 3)), new("b", new("primitive", "u32", null))],
            Kind = new("method", 7),
        };
        var next = Export(new("defined", null, 5));

        var roots = _reader.Read([method, next]);

        Assert.Equal(
            [
                new WitTypeReference.Defined(3),
                new WitTypeReference.Primitive("u32"),
                new WitTypeReference.Primitive("string"),
                new WitTypeReference.Defined(7),
                new WitTypeReference.Defined(5),
            ],
            roots);
    }

    [Fact]
    public void AnExportWithoutAResultOrAResourceNamesOnlyItsParameters()
    {
        var export = Export(null) with { Parameters = [new("a", new("primitive", "u8", null))] };

        Assert.Equal([new WitTypeReference.Primitive("u8")], _reader.Read([export]));
    }

    [Theory]
    [InlineData("bogus", null, null)]
    [InlineData("primitive", "string", 0)]
    [InlineData("primitive", null, null)]
    [InlineData("defined", "u32", 0)]
    [InlineData("defined", null, null)]
    public void AResultThatIsNeitherAPrimitiveNorADefinedTypeIsRejected(string kind, string? primitive, int? definition) =>
        Invalid(() => _reader.Read([Export(new(kind, primitive, definition))]), "reference is invalid");

    [Fact]
    public void AParameterThatIsNeitherIsRejected()
    {
        var export = Export(null) with { Parameters = [new("a", new("bogus", null, null))] };

        Invalid(() => _reader.Read([export]), "reference is invalid");
    }
}
