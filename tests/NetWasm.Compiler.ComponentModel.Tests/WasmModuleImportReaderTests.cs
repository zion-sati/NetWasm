// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class WasmModuleImportReaderTests
{
    // Every import kind, after a custom section and a GC type the reader never decodes, and before sections it skips.
    [Fact]
    public void ReadsImportsOfEveryKindAndSkipsTheRestOfTheModule()
    {
        byte[] module =
        [
            .. Header,
            .. Section(0, [.. Name("note"), 1, 2, 3]),
            .. Section(1, [2, 0x60, 0, 0, 0x5F, 0]),
            .. Section(2,
            [
                5,
                .. Name("Lib.m"), .. Name("f"), 0, 0,
                .. Name("host_ui"), .. Name("table"), 1, 0x70, 0, 1,
                .. Name("env"), .. Name("memory"), 2, 1, 1, 2,
                .. Name("env"), .. Name("flag"), 3, 0x7F, 0,
                .. Name("host_ui"), .. Name("error"), 4, 0, 0,
            ]),
            .. Section(3, [1, 0]),
            .. Section(10, [1, 2, 0, 0x0B]),
        ];

        var imports = Reader(("app.wasm", module)).Read("app.wasm");

        Assert.Equal(
            [
                new WasmModuleImport("Lib.m", "f"),
                new WasmModuleImport("host_ui", "table"),
                new WasmModuleImport("env", "memory"),
                new WasmModuleImport("env", "flag"),
                new WasmModuleImport("host_ui", "error"),
            ],
            imports);
    }

    [Fact]
    public void AModuleWithoutAnImportSectionImportsNothing()
    {
        Assert.Empty(Reader(("empty.wasm", [.. Header])).Read("empty.wasm"));
        Assert.Empty(Reader(("types.wasm", [.. Header, .. Section(1, [1, 0x60, 0, 0])])).Read("types.wasm"));
    }

    [Fact]
    public void RejectsWhatIsNotACoreModule()
    {
        var reader = Reader(
            ("text.wasm", Encoding.UTF8.GetBytes("(module)")),
            ("truncated.wasm", [.. Header, 2, 9, 1, .. Name("Lib.m")]),
            ("kind.wasm", [.. Header, .. Section(2, [1, .. Name("m"), .. Name("x"), 9])]),
            ("trailing.wasm", [.. Header, .. Section(2, [0, 0])]));

        Assert.Contains("'text.wasm' is not a WebAssembly core module",
            Assert.Throws<CompilerException>(() => reader.Read("text.wasm")).Message);
        foreach (var path in new[] { "truncated.wasm", "kind.wasm", "trailing.wasm" })
        {
            Assert.Equal(DiagnosticCode.ComponentContract,
                Assert.Throws<CompilerException>(() => reader.Read(path)).Diagnostic.Code);
        }
        Assert.Throws<ArgumentException>(() => reader.Read(" "));
        Assert.Throws<ArgumentNullException>(() => new WasmModuleImportReader(null!));
    }

    private static byte[] Header => [0, (byte)'a', (byte)'s', (byte)'m', 1, 0, 0, 0];

    private static byte[] Section(byte id, byte[] contents) => [id, (byte)contents.Length, .. contents];

    private static byte[] Name(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return [(byte)bytes.Length, .. bytes];
    }

    private static WasmModuleImportReader Reader(params (string Path, byte[] Bytes)[] files) =>
        new WasmModuleImportReader(new Files(files.ToDictionary(file => file.Path, file => file.Bytes)));

    private sealed class Files(Dictionary<string, byte[]> files) : IByteFileReader
    {
        public byte[] Read(string path) => files[path];
    }
}
