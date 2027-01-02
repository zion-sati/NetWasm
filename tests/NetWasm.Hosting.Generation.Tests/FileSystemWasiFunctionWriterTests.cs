// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class FileSystemWasiFunctionWriterTests
{
    private const string Preopens = "cm32p2|wasi:filesystem/preopens@0.3";
    private const string Files = "wasi:filesystem/types@0.3.2";
    private const string OpenAt = "[async-lower][method]descriptor.open-at";

    private static readonly WasmFunctionImport Drop = new("cm32p2|wasi:filesystem/types@0.3", "descriptor_drop");

    [Theory]
    [InlineData(Preopens, "get-directories", "getDirectories(files)")]
    [InlineData(Files, "descriptor_drop", "dropDescriptor(files)")]
    [InlineData(Files, OpenAt, "openAt(files)")]
    [InlineData(Files, "[async-lower][method]descriptor.stat-at", "statAt(files)")]
    [InlineData(Files, "[async-lower][stream-read-0][method]descriptor.read-via-stream", "readFileStream(files)")]
    [InlineData(Files, "[async-lower][stream-read-0][method]descriptor.read-directory", "readDirectoryStream(files)")]
    [InlineData(Files, "[stream-new-0][method]descriptor.write-via-stream", "createWriteStream(files)")]
    [InlineData(Files, "[method]descriptor.write-via-stream", "writeFile(files)")]
    [InlineData(Files, "[async-lower][future-read-1][method]descriptor.write-via-stream", "readOutcome(files)")]
    public void ServesAProgramThatUsesFiles(string module, string name, string code)
    {
        var import = new WasmFunctionImport(module, name);
        var function = Writer().Write(Request(import, Drop), import);
        Assert.Equal(code, function?.Code.Code);
        Assert.Equal("files", function?.State?.Variable);
    }

    [Fact]
    public void TheProgramsFilesAreOneState()
    {
        var table = new HostWasiTableWriter(Writer()).Write(Request(new(Files, OpenAt), Drop));
        Assert.Contains("    const files = createFileSystem(host, canonical, wasi);\n", table.Code, StringComparison.Ordinal);
        Assert.Equal(["openAt", "createFileSystem", "dropDescriptor", "createCanonicalMemory32"], table.Helpers.Select(helper => helper.Name));
    }

    [Theory]
    [InlineData(Preopens, "get-directories")]
    [InlineData(Files, OpenAt)]
    [InlineData(Files, "[method]descriptor.read-via-stream")]
    [InlineData(Files, "[future-drop-readable-1][method]descriptor.read-via-stream")]
    public void AProgramThatOnlyReadsItsOwnFilesGetsTheNextWriters(string module, string name)
    {
        var own = new HostWasiFunction(new("own"), null);
        var import = new WasmFunctionImport(module, name);
        Assert.False(Request(import).UsesFileSystem);
        Assert.Same(own, Writer(own).Write(Request(import), import));
    }

    [Fact]
    public void EveryOtherInterfaceIsTheNextWriters()
    {
        var own = new HostWasiFunction(new("own"), null);
        WasmFunctionImport[] others = [new("wasi:cli/exit@0.3.2", "exit"), new("app", "descriptor_drop")];
        Assert.All(others, import => Assert.Same(own, Writer(own).Write(Request(import, Drop), import)));
        Assert.False(Request(others).UsesFileSystem);
    }

    [Fact]
    public void AFunctionNobodyServesIsRefused()
    {
        var import = new WasmFunctionImport(Files, "[async-lower][method]descriptor.link-at");
        Assert.True(Request(import).UsesFileSystem);
        Assert.Null(Writer(new HostWasiFunction(new("own"), null)).Write(Request(import), import));
    }

    [Fact]
    public void RequiresItsArguments()
    {
        var functions = FileSystemWasiFunctions.BuiltIn;
        Assert.Throws<ArgumentNullException>("functions", () => new FileSystemWasiFunctionWriter(null!, new BuiltInFilesFinder(), new Fixed(null)));
        Assert.Throws<ArgumentNullException>("files", () => new FileSystemWasiFunctionWriter(functions, null!, new Fixed(null)));
        Assert.Throws<ArgumentNullException>("others", () => new FileSystemWasiFunctionWriter(functions, new BuiltInFilesFinder(), null!));
        Assert.Throws<ArgumentNullException>("request", () => new BuiltInFilesFinder().Find(null!));
        Assert.Throws<ArgumentNullException>("request", () => Writer().Write(null!, Drop));
        Assert.Throws<ArgumentNullException>("import", () => Writer().Write(Request(), null!));
    }

    private static FileSystemWasiFunctionWriter Writer(HostWasiFunction? others = null) =>
        new(FileSystemWasiFunctions.BuiltIn, new BuiltInFilesFinder(), new Fixed(others));

    private static JavaScriptHostRequest Request(params WasmFunctionImport[] imports) => new(
        new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []), [.. imports], "");

    private sealed class Fixed(HostWasiFunction? function) : IHostWasiFunctionWriter
    {
        public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import) => function;
    }
}
