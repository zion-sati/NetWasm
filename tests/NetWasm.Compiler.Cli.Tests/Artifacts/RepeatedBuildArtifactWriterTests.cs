// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.ComponentModel.HotReload;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

public sealed class RepeatedBuildArtifactWriterTests
{
    private readonly List<string> _written = [];

    [Theory]
    [InlineData("b1", "b1", "repeated")]
    [InlineData("b1", "b2", "next")]
    [InlineData("b1", null, "next")]
    [InlineData(null, "b1", "next")]
    [InlineData(null, null, "next")]
    public void OnlyTheSameBuildAgainKeepsItsPatch(string? last, string? build, string expected)
    {
        Writer(last).Write(Request(build is null ? null : new("App", build)));

        Assert.Equal([expected], _written);
    }

    // The same build, for another module than the one there is.
    [Theory]
    [InlineData("b0", "b0", "repeated")]
    [InlineData("b0", null, "next")]
    [InlineData("b1", "b0", "next")]
    public void AModuleThatIsNowNeededWholeIsWritten(string there, string? loadsFrom, string expected)
    {
        var request = Request(new("App", "b1"));
        Writer("b1", there).Write(request with { Compilation = request.Compilation with { LoadPatch = loadsFrom is null ? null : new(loadsFrom, [7]) } });

        Assert.Equal([expected], _written);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var builds = new Builds(null);
        var writer = new Artifacts("", _written);

        Assert.Throws<ArgumentNullException>("builds", () => new RepeatedBuildArtifactWriter(null!, writer, writer));
        Assert.Throws<ArgumentNullException>("repeated", () => new RepeatedBuildArtifactWriter(builds, null!, writer));
        Assert.Throws<ArgumentNullException>("next", () => new RepeatedBuildArtifactWriter(builds, writer, null!));
        Assert.Throws<ArgumentNullException>("request", () => Writer(null).Write(null!));
    }

    private static CompilerArtifactWriteRequest Request(HotReloadBuild? build) =>
        new(CliTestData.Compilation() with { HotReloadBuild = build }, "out/app.wasm", "out/app.callbacks.o");

    private RepeatedBuildArtifactWriter Writer(string? last, string? module = null) =>
        new(new Builds(last is null ? null : new("App", last, module ?? last, null, null)), new Artifacts("repeated", _written), new Artifacts("next", _written));

    private sealed class Builds(HotReloadBuildFile? last) : IHotReloadBuildFileReader
    {
        public HotReloadBuildFile? Read(string coreModulePath)
        {
            Assert.Equal("out/app.wasm", coreModulePath);
            return last;
        }
    }

    private sealed class Artifacts(string name, List<string> written) : ICompilerArtifactWriter
    {
        public void Write(CompilerArtifactWriteRequest request) => written.Add(name);
    }
}
