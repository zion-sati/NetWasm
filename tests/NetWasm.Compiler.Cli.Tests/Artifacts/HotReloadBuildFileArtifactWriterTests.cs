// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.ComponentModel.HotReload;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

public sealed class HotReloadBuildFileArtifactWriterTests
{
    private const string FilePath = "out/app.wasm.hot-reload.json";

    private readonly RecordingFiles _files = new();

    // Whoever finds the file finds the module and the patch it speaks of.
    [Fact]
    public void TheFileGoesFirstAndComesLast()
    {
        Writer().Write(Request(new("App", "b2", "b1"), null));

        Assert.Equal([$"delete:{FilePath}", "artifacts", $"text:{FilePath}"], _files.Operations);
        Assert.Equal("{\n  \"program\": \"App\",\n  \"build\": \"b2\",\n  \"module\": \"b2\",\n  \"from\": \"b1\",\n  \"restart\": null\n}",
            Assert.Single(_files.TextWrites).Content);
    }

    [Fact]
    public void SaysWhyTheProgramStartsAgain()
    {
        Writer().Write(Request(new("App", "b2"), "Shape is gone"));

        Assert.EndsWith("\"from\": null,\n  \"restart\": \"Shape is gone\"\n}", Assert.Single(_files.TextWrites).Content,
            StringComparison.Ordinal);
    }

    // The module there is stays an earlier build's.
    [Fact]
    public void ALoadPatchNamesTheModuleItIsFor()
    {
        var request = Request(new("App", "b3", "b2"), null);
        Writer().Write(request with { Compilation = request.Compilation with { LoadPatch = new("b1", [7]) } });

        Assert.Contains("\"build\": \"b3\",\n  \"module\": \"b1\",\n  \"from\": \"b2\"", Assert.Single(_files.TextWrites).Content, StringComparison.Ordinal);
    }

    [Fact]
    public void AnotherBuildLeavesNoFile()
    {
        Writer().Write(Request(null, null));

        Assert.Equal([$"delete:{FilePath}", "artifacts"], _files.Operations);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("artifacts", () => new HotReloadBuildFileArtifactWriter(null!, _files, _files));
        Assert.Throws<ArgumentNullException>("textFiles", () => new HotReloadBuildFileArtifactWriter(new Artifacts(_files), null!, _files));
        Assert.Throws<ArgumentNullException>("files", () => new HotReloadBuildFileArtifactWriter(new Artifacts(_files), _files, null!));
        Assert.Throws<ArgumentNullException>("request", () => Writer().Write(null!));
    }

    private static CompilerArtifactWriteRequest Request(HotReloadBuild? build, string? restart) =>
        new(CliTestData.Compilation() with { HotReloadBuild = build, RestartReason = restart }, "out/app.wasm", "out/app.callbacks.o");

    private HotReloadBuildFileArtifactWriter Writer() => new(new Artifacts(_files), _files, _files);

    private sealed class Artifacts(RecordingFiles files) : ICompilerArtifactWriter
    {
        public void Write(CompilerArtifactWriteRequest request) => files.Operations.Add("artifacts");
    }
}
