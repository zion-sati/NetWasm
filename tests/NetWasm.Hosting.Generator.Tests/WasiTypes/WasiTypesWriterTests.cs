// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Hosting.Generator.WasiTypes;

namespace NetWasm.Hosting.Generator.Tests.WasiTypes;

public sealed class WasiTypesWriterTests
{
    private static readonly WitDocument Document = new([], [], [], [new(0, null, JsonElement.Parse("{}"), 3)], "");

    [Fact]
    public void TheModuleHasEveryInterface()
    {
        var parts = new Parts(new("Clock", Interface(3, "clock"), []), new("Random", Interface(4, "random"), []));

        var written = new WasiTypesWriter(parts, parts).Write(Document);

        Assert.StartsWith("// Copyright", written, StringComparison.Ordinal);
        Assert.EndsWith(
            "declare module \"netwasm:wasi\" {\n" +
            "  export type ByteChunk = Uint8Array | ArrayBuffer | readonly number[] | number;\n" +
            "  /** A stream the app gives. C# that cannot wait reads only what an Iterable has. */\n" +
            "  export type Source<T> = Iterable<T> | AsyncIterable<T> | ReadableStream<T>;\n" +
            "  Clock\n" +
            "  Random\n" +
            "}\n",
            written, StringComparison.Ordinal);
        Assert.Equal(Document.Types, parts.Scope!.Types);
        Assert.Equal([new(3, "Clock"), new(4, "Random")], parts.Scope.Interfaces.OrderBy(name => name.Key));
    }

    [Fact]
    public void TheShippedTypesHaveEveryFunctionAnAppCanServe()
    {
        var shipped = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "netwasm-wasi.d.ts"));
        foreach (var (served, functions) in ServedWasiImports.All)
        {
            var start = shipped.IndexOf($"/** {served}@", StringComparison.Ordinal);
            Assert.True(start >= 0, $"{served} is missing: run eng/regenerate-hosting-platform-catalog.py");
            var end = shipped.IndexOf("  /** ", start, StringComparison.Ordinal);
            var declared = end < 0 ? shipped[start..] : shipped[start..end];
            Assert.All(functions, function =>
            {
                var name = function.Name.StartsWith("[constructor]", StringComparison.Ordinal)
                    ? "new"
                    : WitTypeScriptName.Camel(function.Name.Split('.')[^1]);
                Assert.Contains(function.Name.StartsWith('[') ? $"      {name}(" : $"    {name}: (", declared, StringComparison.Ordinal);
            });
        }
    }

    // What the program calls on streams and handles is the host's own.
    [Fact]
    public void AnAppServesOnlyWhatItsModulesExport()
    {
        Assert.Equal([new("write-via-stream")], ServedWasiImports.All["wasi:cli/stdout"]);
        Assert.Equal([new("get-directories")], ServedWasiImports.All["wasi:filesystem/preopens"]);
        var files = ServedWasiImports.All["wasi:filesystem/types"];
        Assert.All(files, function => Assert.StartsWith("[method]descriptor.", function.Name, StringComparison.Ordinal));
        Assert.Equal(["[method]descriptor.write-via-stream"], files.Where(function => function.GetsWholeStreams).Select(function => function.Name));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var parts = new Parts();
        Assert.Throws<ArgumentNullException>("reader", () => new WasiTypesWriter(null!, parts));
        Assert.Throws<ArgumentNullException>("writer", () => new WasiTypesWriter(parts, null!));
        Assert.Throws<ArgumentNullException>(() => new WasiTypesWriter(parts, parts).Write(null!));
    }

    private static WitInterface Interface(int id, string name) => new(id, name, "wasi:test@0.3.2", ImmutableDictionary<string, int>.Empty, []);

    private sealed class Parts(params WasiInterface[] interfaces) : IWasiInterfaceReader, IWasiInterfaceWriter
    {
        public WasiTypeScope? Scope { get; private set; }

        public ImmutableArray<WasiInterface> Read(WitDocument document) => [.. interfaces];

        public string Write(WasiInterface declared, WasiTypeScope scope)
        {
            Scope = scope;
            return $"  {declared.Name}\n";
        }
    }
}
