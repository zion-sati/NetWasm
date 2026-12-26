// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Hosting.Generator.WasiTypes;

namespace NetWasm.Hosting.Generator.Tests.WasiTypes;

public sealed class WasiFunctionTypeWriterTests
{
    private static readonly WasiTypeScope Scope = new([], ImmutableDictionary<int, string>.Empty);
    private static readonly WitTypeReference Text = new WitTypeReference.Primitive("text");
    private static readonly WasiFunctionTypeWriter Writer = new(new Names());

    [Fact]
    public void AFunctionTakesItsParametersByName() => Assert.Equal(
        new("maxLen: given text, name: given text", "text"),
        Write(new("get", [new("max-len", Text), new("name", Text)], Text, new("freestanding"))));

    [Fact]
    public void AFunctionMayGetTheClassesOfAnInterface()
    {
        WitFunction send = new("send", [new("name", Text)], null, new("freestanding"));
        Assert.Equal("name: given text, types: Http", Writer.Write(new("send", send) { ClassesOf = "Http" }, Scope).Parameters);
    }

    // What the app gives the host, and the host the app, is the other way round for a function the app calls.
    [Fact]
    public void AFunctionOfTheHostsGivesTheAppItsAnswer() => Assert.Equal(
        new("self: text, name: text", "given text"),
        Writer.Write(new("open", new("[static]file.open", [new("this", Text), new("name", Text)], Text, new("static", 0))) { IsGiven = true }, Scope));

    [Fact]
    public void AnAsyncFunctionMayGiveItsAnswerOrAPromise()
    {
        Assert.Equal(new("", "text | Promise<text>"), Write(new("get", [], Text, new("async-freestanding"))));
        Assert.Equal(new("", "void | Promise<void>"), Write(new("wait", [], null, new("async-freestanding"))));
    }

    // JavaScript has the object a method is of as this.
    [Fact]
    public void AMethodTakesWhatFollowsItsObject() => Assert.Equal(
        new("name: given text", "void"),
        Write(new("[method]file.open", [new("self", Text), new("name", Text)], null, new("method", 0))));

    [Fact]
    public void AResultIsItsValueAndItsErrorIsThrown()
    {
        var scope = Scope with { Types = [Definition(0, "{\"result\":{\"ok\":\"text\",\"err\":null}}"), Definition(1, "{\"result\":{\"ok\":null,\"err\":null}}")] };
        WasiFunctionType Of(int result) =>
            Writer.Write(new("get", new("get", [], new WitTypeReference.Defined(result), new("freestanding"))), scope);
        Assert.Equal(new("", "text"), Of(0));
        Assert.Equal(new("", "void"), Of(1));
    }

    [Fact]
    public void AParameterKnowsWhetherItsStreamsAreWhole() => Assert.Equal(
        new("data: whole given text", "text"),
        Writer.Write(new("write", new("write", [new("data", Text)], Text, new("freestanding"))) { GetsWholeStreams = true }, Scope));

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new WasiFunctionTypeWriter(null!));
        Assert.Throws<ArgumentNullException>(() => Writer.Write(null!, Scope));
        Assert.Throws<ArgumentNullException>(() => Writer.Write(new("get", new("get", [], null, new("freestanding"))), null!));
    }

    private static WasiFunctionType Write(WitFunction function) => Writer.Write(new("name", function), Scope);

    private static WitTypeDefinition Definition(int id, string kind) => new(id, null, JsonElement.Parse(kind), null);

    private sealed class Names : IWasiTypeExpressionWriter
    {
        public string Write(WitTypeReference type, WasiTypeScope scope) =>
            (scope.WholeStreams ? "whole " : "") + (scope.Given ? "given " : "") + ((WitTypeReference.Primitive)type).Name;
    }
}
