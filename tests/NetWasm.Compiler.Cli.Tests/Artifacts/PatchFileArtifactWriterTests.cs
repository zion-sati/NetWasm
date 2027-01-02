// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

public sealed class PatchFileArtifactWriterTests
{
    private readonly RecordingFiles _files = new();

    [Fact]
    public void ThePatchReplacesTheOneBeforeIt()
    {
        Writer().Write(Request([7]));

        Assert.Equal(["delete:out/app.wasm.patch.wasm", "artifacts", "binary:out/app.wasm.patch.wasm"], _files.Operations);
        Assert.Equal([7], Assert.Single(_files.BinaryWrites).Content);
    }

    [Fact]
    public void ACompileWithoutAPatchLeavesNone()
    {
        Writer().Write(Request(null));

        Assert.Equal(["delete:out/app.wasm.patch.wasm", "artifacts"], _files.Operations);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("artifacts", () => new PatchFileArtifactWriter(null!, _files, _files));
        Assert.Throws<ArgumentNullException>("binaryFiles", () => new PatchFileArtifactWriter(new Artifacts(_files), null!, _files));
        Assert.Throws<ArgumentNullException>("files", () => new PatchFileArtifactWriter(new Artifacts(_files), _files, null!));
        Assert.Throws<ArgumentNullException>("request", () => Writer().Write(null!));
    }

    private static CompilerArtifactWriteRequest Request(byte[]? patch) =>
        new(CliTestData.Compilation() with { Patch = patch }, "out/app.wasm", "out/app.callbacks.o");

    private PatchFileArtifactWriter Writer() => new(new Artifacts(_files), _files, _files);

    private sealed class Artifacts(RecordingFiles files) : ICompilerArtifactWriter
    {
        public void Write(CompilerArtifactWriteRequest request) => files.Operations.Add("artifacts");
    }
}
