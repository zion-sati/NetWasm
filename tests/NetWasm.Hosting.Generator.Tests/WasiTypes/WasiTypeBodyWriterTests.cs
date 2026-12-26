// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Hosting.Generator.WasiTypes;
using NetWasm.Hosting.Generator.WasiTypes.Kinds;

namespace NetWasm.Hosting.Generator.Tests.WasiTypes;

public sealed class WasiTypeBodyWriterTests
{
    private static readonly WasiTypeScope Scope = new([], ImmutableDictionary<int, string>.Empty);
    private static readonly WasiTypeBodyWriter Writer = new(new Dictionary<string, IWasiTypeKindWriter>
    {
        ["pair"] = new PairWriter(),
    }.ToFrozenDictionary());

    [Fact]
    public void ADefinitionGoesToTheWriterOfItsKind() =>
        Assert.Equal("\"u8\" and u8", Writer.Write(Definition("{\"pair\":\"u8\"}"), Scope, new Names()));

    [Theory]
    [InlineData("{\"map\":1}", "map")]
    [InlineData("\"resource\"", "resource")]
    public void AKindWithoutAWriterIsNamed(string kind, string name) => Assert.Contains(
        $"'{name}'",
        Assert.Throws<InvalidDataException>(() => Writer.Write(Definition(kind), Scope, new Names())).Message,
        StringComparison.Ordinal);

    [Fact]
    public void RejectsMissingArguments()
    {
        var definition = Definition("{\"pair\":1}");
        Assert.Throws<ArgumentNullException>(() => new WasiTypeBodyWriter(null!));
        Assert.Throws<ArgumentNullException>(() => Writer.Write(null!, Scope, new Names()));
        Assert.Throws<ArgumentNullException>(() => Writer.Write(definition, null!, new Names()));
        Assert.Throws<ArgumentNullException>(() => Writer.Write(definition, Scope, null!));
    }

    private static WitTypeDefinition Definition(string kind) => new(0, null, JsonElement.Parse(kind), null);

    private sealed class PairWriter : IWasiTypeKindWriter
    {
        public string Write(JsonElement definition, WasiTypeScope scope, IWasiTypeExpressionWriter types)
        {
            Assert.Same(Scope, scope);
            return $"{definition.GetRawText()} and {types.Write(new WitTypeReference.Primitive("u8"), scope)}";
        }
    }

    private sealed class Names : IWasiTypeExpressionWriter
    {
        public string Write(WitTypeReference type, WasiTypeScope scope) => ((WitTypeReference.Primitive)type).Name;
    }
}
