// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class ServedFilesTests
{
    private const string Preopens = "wasi:filesystem/preopens";
    private const string Input = "wasi:cli/stdin";

    private static readonly WasmFunctionImport Read = new($"cm32p2|{Input}@0.3", "read-via-stream");
    private static readonly WasmFunctionImport Open = new("cm32p2|wasi:filesystem/types@0.3", "[async-lower][method]descriptor.open-at");
    private static readonly WasmFunctionImport ReadFile = new("cm32p2|wasi:filesystem/types@0.3", "[method]descriptor.read-via-stream");

    // Also for a program that only reads its own files, which come through the same interface.
    [Fact]
    public void TheFilesAreTheApps()
    {
        var request = Request(new(Preopens + "@0.3", "./files.mjs"), Open, ReadFile);
        Assert.False(request.UsesFileSystem);
        var table = new HostWasiTableWriter(Writer()).Write(request);
        Assert.Contains(
            """
                const waits = createWaits(host, canonical);
                const files = createServedFiles(host, canonical, waits, wasi_filesystem_preopens_0_3_getDirectories, wasi.files);

            """, table.Code, StringComparison.Ordinal);
        Assert.Contains(new("host-served-file-streams.mjs", "readFile"), table.Helpers);
        Assert.Contains(new("host-wasi-file-paths.mjs", "openAt"), table.Helpers);
        Assert.Contains(table.Helpers, helper => helper.Module == "./files.mjs" && helper.Name == "getDirectories");
    }

    [Fact]
    public void WithoutTheAppsFilesTheNextWriterServes()
    {
        Assert.Null(Finder().Find(Request(null, Open)));
        Assert.Null(Finder().Find(Request(new(Input, null), Open)));
        Assert.Null(Writer().Write(Request(null, Open), Open));
    }

    // Both tables serve what the program may import, whoever has the files.
    [Fact]
    public void BothKindsOfFilesHaveTheSameFunctions() => Assert.Equal(
        FileSystemWasiFunctions.BuiltIn.OrderBy(function => function.Key).Select(function => (function.Key, function.Value.Code)),
        FileSystemWasiFunctions.Served.OrderBy(function => function.Key).Select(function => (function.Key, function.Value.Code)));

    // The host's operations that change files come only with the host's own files, and only when the program imports them.
    [Theory]
    [InlineData("create-directory-at", "createDirectoryAt")]
    [InlineData("readlink-at", "readlinkAt")]
    [InlineData("remove-directory-at", "removeDirectoryAt")]
    [InlineData("rename-at", "renameAt")]
    [InlineData("set-size", "setSize")]
    [InlineData("set-times-at", "setTimesAt")]
    [InlineData("symlink-at", "symlinkAt")]
    [InlineData("unlink-file-at", "unlinkFileAt")]
    public void OnlyTheHostsFilesBringItsOperations(string import, string helper)
    {
        var key = "wasi:filesystem/types#[async-lower][method]descriptor." + import;
        Assert.Equal(new("host-wasi-file-changes.mjs", helper), Assert.Single(FileSystemWasiFunctions.BuiltIn[key].Helpers));
        Assert.Equal(new("host-wasi-file-paths.mjs", helper), Assert.Single(FileSystemWasiFunctions.Served[key].Helpers));
    }

    // A mount goes into the host's own file system, which this program does not use.
    [Fact]
    public void JavaScriptMountsOnlyIntoTheHostsFiles()
    {
        WasmFunctionImport sync = new(Open.Module, "[async-lower][method]descriptor.sync");
        Assert.True(Request(null, sync).MountsFiles);
        Assert.False(Request(new(Preopens, null), sync).MountsFiles);
        Assert.False(Request(null, Open).MountsFiles);
    }

    // Opening counts whoever has the files and whatever is opened, even only the program's own type names.
    [Fact]
    public void AProgramOpensFilesOnlyThroughTheFileInterfaces()
    {
        Assert.True(Request(null, Open).OpensFiles);
        Assert.True(Request(new(Preopens, null), ReadFile).OpensFiles);
        Assert.False(Request(null, Read).OpensFiles);
        Assert.False(Request(null).OpensFiles);
    }

    // A program that opens files may open its own, and any other takes them from its host.
    [Fact]
    public void AProgramReadsItsSymbolsFromAFileOrItsHost()
    {
        Assert.True(Request(null, Open).ReadsSymbols);
        Assert.True(Request(null, new WasmFunctionImport("netwasm.host.v1", "symbols_read")).ReadsSymbols);
        Assert.False(Request(null, new WasmFunctionImport("app", "symbols_read")).ReadsSymbols);
        Assert.False(Request(null, new WasmFunctionImport("netwasm.host.v1", "task_completed")).ReadsSymbols);
        Assert.False(Request(null).ReadsSymbols);
    }

    // What the app serves may be done later, so the program needs what it waits with.
    [Fact]
    public void AProgramWaitsForWhatTheAppServes()
    {
        Assert.True(Request(new(Preopens, null), Open).Waits);
        Assert.True(Request(new(Input + "@0.3", null), Read).Waits);
        Assert.False(Request(null, Open, Read).Waits);
        Assert.False(Request(new(Preopens, null), Read).Waits);
        Assert.False(Request(new(Input, null), Open).Waits);
    }

    [Fact]
    public void RequiresItsArguments()
    {
        Assert.Throws<ArgumentNullException>("callees", () => new ServedFilesFinder(null!));
        Assert.Throws<ArgumentNullException>("request", () => Finder().Find(null!));
    }

    private static ServedFilesFinder Finder() => new(new ServedFunctionCalleeWriter(ServedFunctionCalleeWriter.SuppliedFunction));

    private static FileSystemWasiFunctionWriter Writer() => new(FileSystemWasiFunctions.Served, Finder(), new Nothing());

    private static JavaScriptHostRequest Request(ServedWasiInterface? served, params WasmFunctionImport[] imports) =>
        new(new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []), [.. imports], "")
        {
            ServedInterfaces = served is null ? [] : [served],
        };

    private sealed class Nothing : IHostWasiFunctionWriter
    {
        public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import) => null;
    }
}
