// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using Xunit;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

public sealed class CoreModuleFileWriterTests
{
    private readonly RecordingFiles _files = new();

    [Fact]
    public void AWholeModuleNeedsNoLoadPatch()
    {
        var compilation = CliTestData.Compilation();

        new CoreModuleFileWriter(_files, _files).Write("out/app.wasm", compilation);

        Assert.Equal(["delete:out/app.wasm.load.wasm", "binary:out/app.wasm"], _files.Operations);
        Assert.Same(compilation.CoreModule, Assert.Single(_files.BinaryWrites).Content);
    }

    [Fact]
    public void ALoadPatchLeavesTheModuleThereIs()
    {
        new CoreModuleFileWriter(_files, _files).Write("out/app.wasm", CliTestData.Compilation() with { LoadPatch = new("b1", [7]) });

        Assert.Equal(["binary:out/app.wasm.load.wasm"], _files.Operations);
        Assert.Equal([7], Assert.Single(_files.BinaryWrites).Content);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var writer = new CoreModuleFileWriter(_files, _files);
        Assert.Throws<ArgumentNullException>("binaryFiles", () => new CoreModuleFileWriter(null!, _files));
        Assert.Throws<ArgumentNullException>("files", () => new CoreModuleFileWriter(_files, null!));
        Assert.Throws<ArgumentNullException>("coreModulePath", () => writer.Write(null!, CliTestData.Compilation()));
        Assert.Throws<ArgumentNullException>("compilation", () => writer.Write("app.wasm", null!));
    }
}
