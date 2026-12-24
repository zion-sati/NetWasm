// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Hosting.Generator.WasiTypes;

namespace NetWasm.Hosting.Generator.Tests.WasiTypes;

public sealed class ServedWasiInterfaceReaderTests
{
    private static readonly WitFunction Now = new("now", [], null, new("freestanding"));
    private static readonly WitFunction Wait = new("wait-for", [], null, new("async-freestanding"));
    private static readonly WitFunction Until = new("wait-until", [], null, new("async-freestanding"));

    [Fact]
    public void ReadsOnlyWhatAnAppCanServe()
    {
        var clock = Interface("test-clock", Now, Until, Wait);
        var read = Assert.Single(Reader("now", "wait-for").Read(Document(Interface("other"), clock)));
        Assert.Equal("TestClock", read.Name);
        Assert.Same(clock, read.Contract);
        Assert.Equal([new WasiFunction("now", Now), new WasiFunction("waitFor", Wait)], read.Functions);
        Assert.Empty(read.Resources);
    }

    [Fact]
    public void AMethodIsItsResources()
    {
        var write = new WitFunction("[method]file.write-at", [], null, new("method", 7));
        var read = Assert.Single(new ServedWasiInterfaceReader(new Dictionary<string, ImmutableArray<ServedWasiImport>>
        {
            ["wasi:test/test-clock"] = [new(write.Name) { GetsWholeStreams = true }, new("now")],
        }.ToFrozenDictionary()).Read(Document(Interface("test-clock", write, Now))));
        Assert.Equal([new WasiFunction("now", Now)], read.Functions);
        Assert.Equal([new WasiFunction("writeAt", write) { GetsWholeStreams = true }], read.Resources[7]);
    }

    [Fact]
    public void AClassOfTheHostsHasItsConstructorAndStatics()
    {
        var (create, open) = (new WitFunction("[constructor]file", [], null, new("constructor", 7)), new WitFunction("[static]file.open-at", [], null, new("static", 7)));
        var read = Assert.Single(new ServedWasiInterfaceReader(new Dictionary<string, ImmutableArray<ServedWasiImport>>
        {
            ["wasi:test/test-clock"] = [new(create.Name) { IsGiven = true }, new(open.Name) { IsGiven = true }],
        }.ToFrozenDictionary()).Read(Document(Interface("test-clock", create, open))));
        Assert.Equal(
            [new WasiFunction("file", create) { IsGiven = true }, new WasiFunction("openAt", open) { IsGiven = true }],
            read.Resources[7]);
        Assert.True(read.Resources[7][0].IsConstructor);
        Assert.False(read.Resources[7][1].IsMethod);
    }

    [Fact]
    public void AFunctionThatGetsClassesNamesTheirInterface()
    {
        var read = new ServedWasiInterfaceReader(new Dictionary<string, ImmutableArray<ServedWasiImport>>
        {
            ["wasi:test/test-clock"] = [new("now") { ClassesOf = "wasi:test/other-types" }],
        }.ToFrozenDictionary()).Read(Document(Interface("other-types"), Interface("test-clock", Now)));
        Assert.Equal("OtherTypes", Assert.Single(Assert.Single(read).Functions).ClassesOf);
    }

    [Fact]
    public void AnInterfaceNamedAsAnotherTakesItsPackagesName()
    {
        var others = new WitInterface(1, "test-clock", "wasi:sockets@0.3.2", ImmutableDictionary<string, int>.Empty, []);
        Assert.Equal("TestTestClock", Assert.Single(Reader("now").Read(Document(others, Interface("test-clock", Now)))).Name);
    }

    [Fact]
    public void AnInterfaceOrAFunctionTheWitLacksIsNamed()
    {
        Assert.Contains("'wasi:test/test-clock'", Failure(Reader("now"), Document()), StringComparison.Ordinal);
        Assert.Contains("'later'", Failure(Reader("later"), Document(Interface("test-clock", Now))), StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new ServedWasiInterfaceReader(null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!));
    }

    private static string Failure(ServedWasiInterfaceReader reader, WitDocument document) =>
        Assert.Throws<InvalidDataException>(() => reader.Read(document)).Message;

    private static ServedWasiInterfaceReader Reader(params string[] functions) => new(
        new Dictionary<string, ImmutableArray<ServedWasiImport>>
        {
            ["wasi:test/test-clock"] = [.. functions.Select(name => new ServedWasiImport(name))],
        }.ToFrozenDictionary());

    private static WitInterface Interface(string name, params WitFunction[] functions) =>
        new(0, name, "wasi:test@0.3.2", ImmutableDictionary<string, int>.Empty, [.. functions]);

    private static WitDocument Document(params WitInterface[] interfaces) => new([], [.. interfaces], [], [], "");
}
