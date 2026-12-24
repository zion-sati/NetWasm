// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Wasm;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

public sealed class CompilerCallbackObjectWriterTests
{
    private readonly RecordingFiles _files = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new CompilerCallbackObjectWriter(null!, _files));
        Assert.Throws<ArgumentNullException>(() => new CompilerCallbackObjectWriter(_files, null!));
        Assert.Throws<ArgumentNullException>(() => Writer().Write(null!, null));
    }

    [Fact]
    public void SupportIsWrittenAsTheObjectFile()
    {
        var support = CliTestData.CallbackSupport(WasmValueType.I32);

        Writer().Write("out/app.callbacks.o", support);

        Assert.Equal(["binary:out/app.callbacks.o"], _files.Operations);
        Assert.Equal(support.ObjectBytes, Assert.Single(_files.BinaryWrites).Content);
    }

    [Fact]
    public void NoSupportRemovesAStaleObjectFile()
    {
        Writer().Write("out/app.callbacks.o", null);

        Assert.Equal(["delete:out/app.callbacks.o"], _files.Operations);
    }

    private CompilerCallbackObjectWriter Writer() => new(_files, _files);
}
