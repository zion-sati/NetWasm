// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.JavaScriptHosts;

namespace NetWasm.Compiler.Tasks.Tests.JavaScriptHosts;

public sealed class TypeNameFileWriterTests
{
    [Fact]
    public void EachTypesDisplayTextIsWrittenByItsId() =>
        Assert.Equal("""{"5":"App.Broken","70":"App.Box<int>+Café \"x\""}""",
            Write([Type(70, "App.Box<int>+Café \"x\""), Type(5, "App.Broken")]));

    [Fact]
    public void ATypeWithoutDisplayTextHasNoName() => Assert.Equal("{}", Write([Type(5, null)]));

    [Fact]
    public void AProgramWithoutNamesHasAnEmptyObject() => Assert.Equal("{}", Write([]));

    [Fact]
    public void MissingValuesAreRejected()
    {
        var files = new Files([]);
        var symbols = new TypeSymbolReader();
        Assert.Throws<ArgumentNullException>("reader", () => new TypeNameFileWriter(null!, symbols, files));
        Assert.Throws<ArgumentNullException>("symbols", () => new TypeNameFileWriter(files, null!, files));
        Assert.Throws<ArgumentNullException>("files", () => new TypeNameFileWriter(files, symbols, null!));
        Assert.Throws<ArgumentException>("typeSymbolsPath", () => new TypeNameFileWriter(files, symbols, files).Write(" ", "names.json"));
        Assert.Throws<ArgumentException>("outputPath", () => new TypeNameFileWriter(files, symbols, files).Write("App.wasm.type-symbols", " "));
    }

    private static SymbolSidecarEntry Type(int id, string? displayText) => new(id, ["Name", null, "Full.Name", displayText]);

    private static string Write(ImmutableArray<SymbolSidecarEntry> types)
    {
        var files = new Files(new SymbolSidecarWriter().Write(SymbolSidecarKind.Type, new('a', 32), types).Bytes);
        new TypeNameFileWriter(files, new TypeSymbolReader(), files).Write("App.wasm.type-symbols", "names.json");
        Assert.Equal(("App.wasm.type-symbols", "names.json"), (files.ReadPath, files.WrittenPath));
        return Encoding.UTF8.GetString(files.Written!);
    }

    private sealed class Files(byte[] content) : IByteFileReader, IByteArtifactWriter
    {
        public string? ReadPath { get; private set; }
        public string? WrittenPath { get; private set; }
        public byte[]? Written { get; private set; }

        public byte[] Read(string path)
        {
            ReadPath = path;
            return content;
        }

        public void Write(string path, byte[] bytes) => (WrittenPath, Written) = (path, bytes);
    }
}
