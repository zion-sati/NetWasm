// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

public sealed class HotReloadBuildFileReaderTests
{
    [Fact]
    public void ReadsWhichBuildTheFileNames() =>
        Assert.Equal(new("App", "b2", "b0", "b1", null), Read("""{"program":"App","build":"b2","module":"b0","from":"b1","restart":null}"""));

    // A stopped build may leave a part of the file, or nothing.
    [Theory]
    [InlineData("""{"program":"App","bui""")]
    [InlineData("")]
    [InlineData("null")]
    public void KnowsNothingFromABrokenFile(string content) => Assert.Null(Read(content));

    [Fact]
    public void KnowsNothingWithoutAFile()
    {
        Assert.Null(new HotReloadBuildFileReader(new InMemoryTextFiles()).Read("out/app.wasm"));
        Assert.Null(new HotReloadBuildFileReader(new Failing(new DirectoryNotFoundException())).Read("out/app.wasm"));
    }

    [Fact]
    public void AFileThatCannotBeReadStopsTheBuild() => Assert.Throws<UnauthorizedAccessException>(
        () => new HotReloadBuildFileReader(new Failing(new UnauthorizedAccessException())).Read("out/app.wasm"));

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("files", () => new HotReloadBuildFileReader(null!));
        Assert.Throws<ArgumentNullException>("coreModulePath", () => new HotReloadBuildFileReader(new InMemoryTextFiles()).Read(null!));
    }

    private static HotReloadBuildFile? Read(string content) =>
        new HotReloadBuildFileReader(new InMemoryTextFiles(new() { ["out/app.wasm.hot-reload.json"] = content })).Read("out/app.wasm");

    private sealed class Failing(Exception exception) : ITextFileReader
    {
        public string Read(string path) => throw exception;
    }
}
