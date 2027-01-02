// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Hosting.Generator.WasiTypes;
using NetWasm.Hosting.Generator.WasiTypes.Kinds;

namespace NetWasm.Hosting.Generator.Tests.WasiTypes;

public sealed class WasiTypeKindWriterTests
{
    [Fact]
    public void AnAliasIsTheTypeItNames() => Assert.Equal("<7>", Write(new AliasTypeKindWriter(), "7"));

    [Fact]
    public void BytesAreOneArrayAndOtherListsAnother()
    {
        Assert.Equal("Uint8Array", Write(new ListTypeKindWriter(), "\"u8\""));
        Assert.Equal("Array<<string>>", Write(new ListTypeKindWriter(), "\"string\""));
    }

    [Fact]
    public void AnOptionMayBeUndefined() =>
        Assert.Equal("<u32> | undefined", Write(new OptionTypeKindWriter(), "\"u32\""));

    [Fact]
    public void ATupleIsAnArrayOfItsTypes() =>
        Assert.Equal("[<u64>, <3>]", Write(new TupleTypeKindWriter(), "{\"types\":[\"u64\",3]}"));

    [Fact]
    public void ARecordHasItsFieldsInCamelCase() => Assert.Equal(
        "{ seconds: <s64>; linkCount: <2> }",
        Write(new RecordTypeKindWriter(),
            "{\"fields\":[{\"name\":\"seconds\",\"type\":\"s64\"},{\"name\":\"link-count\",\"type\":2}]}"));

    [Fact]
    public void ARecordMayLeaveAnOptionOut() => Assert.Equal(
        "{ size?: <0>; time: <1> }",
        Write(new RecordTypeKindWriter(), "{\"fields\":[{\"name\":\"size\",\"type\":0},{\"name\":\"time\",\"type\":1}]}"));

    [Fact]
    public void FlagsAreBooleansThatMayBeLeftOut() => Assert.Equal(
        "{ read?: boolean; fileSync?: boolean }",
        Write(new FlagsTypeKindWriter(), "{\"flags\":[{\"name\":\"read\"},{\"name\":\"file-sync\"}]}"));

    [Fact]
    public void AVariantIsTaggedWithItsValue() => Assert.Equal(
        "{ tag: \"no-entry\" } | { tag: \"other\"; val: <2> } | { tag: \"text\"; val?: <0> }",
        Write(new VariantTypeKindWriter(),
            "{\"cases\":[{\"name\":\"no-entry\",\"type\":null},{\"name\":\"other\",\"type\":2},{\"name\":\"text\",\"type\":0}]}"));

    [Fact]
    public void AHandleIsItsResource()
    {
        Assert.Equal("<4>", Write(new HandleTypeKindWriter(), "{\"own\":4}"));
        Assert.Equal("<4>", Write(new HandleTypeKindWriter(), "{\"borrow\":4}"));
    }

    [Fact]
    public void AnEnumIsOneOfItsNames() => Assert.Equal(
        "\"io\" | \"illegal-byte-sequence\"",
        Write(new EnumTypeKindWriter(), "{\"cases\":[{\"name\":\"io\"},{\"name\":\"illegal-byte-sequence\"}]}"));

    [Fact]
    public void AResultIsTaggedAndNeedsNoEmptyValue()
    {
        var writer = new ResultTypeKindWriter();
        Assert.Equal("{ tag: \"ok\"; val?: void } | { tag: \"err\"; val: <2> }", Write(writer, "{\"ok\":null,\"err\":2}"));
        Assert.Equal("{ tag: \"ok\"; val?: <0> } | { tag: \"err\"; val?: void }", Write(writer, "{\"ok\":0,\"err\":null}"));
        Assert.Equal("{ tag: \"ok\"; val: <u8> } | { tag: \"err\"; val?: void }", Write(writer, "{\"ok\":\"u8\",\"err\":null}"));
    }

    // The host writes one form of a stream and reads several.
    [Fact]
    public void AStreamTheAppGivesHasMoreForms()
    {
        var writer = new StreamTypeKindWriter();
        Assert.Equal("Source<ByteChunk>", Write(writer, "\"u8\""));
        Assert.Equal("Source<<string>>", Write(writer, "\"string\""));
        Assert.Equal("AsyncIterable<Uint8Array>", Write(writer, "\"u8\"", given: true));
        Assert.Equal("AsyncIterable<<string>>", Write(writer, "\"string\"", given: true));
        Assert.Equal("Iterable<Uint8Array> & AsyncIterable<Uint8Array>", writer.Write(
            JsonElement.Parse("\"u8\""), Scope with { Given = true, WholeStreams = true }, new Names()));
    }

    [Fact]
    public void AFutureTheAppGivesMayBeItsValue()
    {
        Assert.Equal("<u8> | Promise<<u8>>", Write(new FutureTypeKindWriter(), "\"u8\""));
        Assert.Equal("Promise<<u8>>", Write(new FutureTypeKindWriter(), "\"u8\"", given: true));
    }

    [Fact]
    public void EveryKindMadeOfTypesNeedsTheirWriter()
    {
        IWasiTypeKindWriter[] writers =
        [
            new AliasTypeKindWriter(), new FutureTypeKindWriter(), new ListTypeKindWriter(), new OptionTypeKindWriter(),
            new RecordTypeKindWriter(), new ResultTypeKindWriter(), new StreamTypeKindWriter(), new TupleTypeKindWriter(),
            new HandleTypeKindWriter(), new VariantTypeKindWriter(),
        ];
        Assert.All(writers, writer => Assert.Throws<ArgumentNullException>("types", () => writer.Write(default, Scope, null!)));
        Assert.Throws<ArgumentNullException>("scope", () => new FutureTypeKindWriter().Write(default, null!, new Names()));
        Assert.Throws<ArgumentNullException>("scope", () => new RecordTypeKindWriter().Write(default, null!, new Names()));
        Assert.Throws<ArgumentNullException>("scope", () => new ResultTypeKindWriter().Write(default, null!, new Names()));
        Assert.Throws<ArgumentNullException>("scope", () => new StreamTypeKindWriter().Write(default, null!, new Names()));
        Assert.Throws<ArgumentNullException>("scope", () => new VariantTypeKindWriter().Write(default, null!, new Names()));
    }

    private static readonly WasiTypeScope Scope = new(
        [Definition(0, "{\"option\":\"u8\"}"), Definition(1, "{\"type\":\"u8\"}"), Definition(2, "\"resource\"")],
        ImmutableDictionary<int, string>.Empty);

    private static WitTypeDefinition Definition(int id, string kind) => new(id, null, JsonElement.Parse(kind), null);

    private static string Write(IWasiTypeKindWriter writer, string json, bool given = false) =>
        writer.Write(JsonElement.Parse(json), Scope with { Given = given }, new Names());

    private sealed class Names : IWasiTypeExpressionWriter
    {
        public string Write(WitTypeReference type, WasiTypeScope scope) => type switch
        {
            WitTypeReference.Primitive primitive => $"<{primitive.Name}>",
            WitTypeReference.Defined defined => $"<{defined.Id}>",
            _ => throw new InvalidOperationException(),
        };
    }
}
