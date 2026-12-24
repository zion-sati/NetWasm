// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Hosting.Generator.WasiTypes;

namespace NetWasm.Hosting.Generator.Tests.WasiTypes;

public sealed class WasiTypeExpressionWriterTests
{
    private static readonly WasiTypeScope Scope = new(
        [Definition(0, "file-size", 4), Definition(1, "file-size", 5), Definition(2, null, null), Definition(3, "mark", null)],
        ImmutableDictionary<int, string>.Empty.Add(4, "Files"));

    private readonly RecordingBodies _bodies = new();

    [Theory]
    [InlineData("bool", "boolean")]
    [InlineData("u8", "number")]
    [InlineData("f64", "number")]
    [InlineData("s64", "bigint")]
    [InlineData("u64", "bigint")]
    [InlineData("char", "string")]
    [InlineData("string", "string")]
    public void APrimitiveHasItsJavaScriptType(string primitive, string expected) =>
        Assert.Equal(expected, Writer().Write(new WitTypeReference.Primitive(primitive), Scope));

    [Fact]
    public void ATypeOfADeclaredInterfaceIsNamed() =>
        Assert.Equal("Files.FileSize", Writer().Write(new WitTypeReference.Defined(0), Scope));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AnyOtherTypeIsWrittenOut(int id)
    {
        var writer = Writer();
        Assert.Equal("body", writer.Write(new WitTypeReference.Defined(id), Scope));
        Assert.Same(Scope.Types[id], _bodies.Definition);
        Assert.Same(writer, _bodies.Expressions);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new WasiTypeExpressionWriter(null!));
        Assert.Throws<ArgumentNullException>(() => Writer().Write(null!, Scope));
        Assert.Throws<ArgumentNullException>(() => Writer().Write(new WitTypeReference.Defined(0), null!));
    }

    private WasiTypeExpressionWriter Writer() => new(_bodies);

    private static WitTypeDefinition Definition(int id, string? name, int? owner) =>
        new(id, name, JsonElement.Parse("{}"), owner);

    private sealed class RecordingBodies : IWasiTypeBodyWriter
    {
        public WitTypeDefinition? Definition { get; private set; }
        public IWasiTypeExpressionWriter? Expressions { get; private set; }

        public string Write(WitTypeDefinition definition, WasiTypeScope scope, IWasiTypeExpressionWriter expressions)
        {
            (Definition, Expressions) = (definition, expressions);
            return "body";
        }
    }
}
