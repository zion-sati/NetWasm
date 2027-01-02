// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Hosting.Generator.WasiTypes;

namespace NetWasm.Hosting.Generator.Tests.WasiTypes;

public sealed class WasiInterfaceWriterTests
{
    private static readonly WasiTypeScope Scope = new([Definition(0), Definition(1)], ImmutableDictionary<int, string>.Empty);
    private static readonly Parts Others = new();
    private static readonly WasiInterfaceWriter Writer = new(Others, Others, Others);

    [Fact]
    public void AnInterfaceHasItsFunctionsAndANamespaceOfItsTypes() => Assert.Equal(
        "  /** wasi:test/clock@0.3.2 */\n" +
        "  export interface Clock {\n" +
        "    now: (given to now) => answer of now;\n" +
        "  }\n" +
        "  export namespace Clock {\n" +
        "    type Mark = body 0;\n" +
        "    type WallTime = body 1;\n" +
        "  }\n",
        Writer.Write(new("Clock", Interface(("wall-time", 1), ("mark", 0)), [Function("now")]), Scope));

    [Fact]
    public void AResourceIsAnInterfaceOfItsMethods() => Assert.Equal(
        "  /** wasi:test/clock@0.3.2 */\n" +
        "  export namespace Files {\n" +
        "    interface File {\n" +
        "      read(given to read): answer of read;\n" +
        "    }\n" +
        "  }\n",
        Writer.Write(
            new("Files", Interface(("file", 1)), [])
            {
                Resources = ImmutableDictionary<int, ImmutableArray<WasiFunction>>.Empty.Add(1, [Function("read", "method")]),
            },
            Scope));

    [Fact]
    public void AResourceTheHostHasTheClassOfIsAMemberOfTheInterface() => Assert.Equal(
        "  /** wasi:test/clock@0.3.2 */\n" +
        "  export interface Files {\n" +
        "    File: {\n" +
        "      new(given to new): answer of new;\n" +
        "      \"new\"(given to new): answer of new;\n" +
        "      open(given to open): answer of open;\n" +
        "    };\n" +
        "  }\n" +
        "  export namespace Files {\n" +
        "    interface File {\n" +
        "      read(given to read): answer of read;\n" +
        "    }\n" +
        "  }\n",
        Writer.Write(
            new("Files", Interface(("file", 1)), [])
            {
                Resources = ImmutableDictionary<int, ImmutableArray<WasiFunction>>.Empty.Add(
                    1, [Function("new", "constructor"), Function("new", "static"), Function("open", "async-static"), Function("read", "async-method")]),
            },
            Scope));

    [Fact]
    public void AnInterfaceWithoutTypesHasNoNamespace() => Assert.DoesNotContain(
        "namespace", Writer.Write(new("Clock", Interface(), [Function("now")]), Scope), StringComparison.Ordinal);

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("functions", () => new WasiInterfaceWriter(null!, Others, Others));
        Assert.Throws<ArgumentNullException>("bodies", () => new WasiInterfaceWriter(Others, null!, Others));
        Assert.Throws<ArgumentNullException>("expressions", () => new WasiInterfaceWriter(Others, Others, null!));
        Assert.Throws<ArgumentNullException>("declared", () => Writer.Write(null!, Scope));
        Assert.Throws<ArgumentNullException>("scope", () => Writer.Write(new("Clock", Interface(), []), null!));
    }

    private static WasiFunction Function(string name, string kind = "freestanding") => new(name, new(name, [], null, new(kind)));

    private static WitInterface Interface(params (string Name, int Id)[] types) =>
        new(3, "clock", "wasi:test@0.3.2", types.ToImmutableDictionary(type => type.Name, type => type.Id), []);

    private static WitTypeDefinition Definition(int id) => new(id, null, JsonElement.Parse("{}"), 3);

    private sealed class Parts : IWasiFunctionTypeWriter, IWasiTypeBodyWriter, IWasiTypeExpressionWriter
    {
        public WasiFunctionType Write(WasiFunction function, WasiTypeScope scope) =>
            new($"given to {function.Name}", $"answer of {function.Name}");

        public string Write(WitTypeDefinition definition, WasiTypeScope scope, IWasiTypeExpressionWriter expressions)
        {
            Assert.Same(this, expressions);
            return $"body {definition.Id}";
        }

        public string Write(WitTypeReference type, WasiTypeScope scope) => throw new InvalidOperationException();
    }
}
