// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json.Serialization.Metadata;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Tests.Diagnostics;

// The receiver flow report goes among the diagnostic artifacts, else beside the diagnostic log, else nowhere: a compile
// that asks for neither writes no file.
public sealed class CompilerReceiverFlowReportWriterTests
{
    private static readonly ReceiverFlowReport Report = new(0, 0, [], 0, 0, 0, 0, null!, null!, [], [], []);

    [Theory]
    [InlineData("trace", null, "trace")]
    [InlineData(null, "build.log", "build.log.receiver-flow.json")]
    [InlineData(null, null, null)]
    public void TheReportGoesWhereTheCompileKeepsItsDiagnostics(string? artifact, string? log, string? written)
    {
        var json = new RecordingJson();
        var writer = new CompilerReceiverFlowReportWriter(new Paths(artifact), new LogPaths(log), json);

        writer.Write(new CompilerOptions("input.dll", [], "Entry", "Run", []), Report);
        writer.Write(new CompilerOptions("input.dll", [], "Entry", "Run", []), null);

        Assert.Equal(written is null ? [] : [written], json.Paths);
    }

    private sealed class Paths(string? path) : ICompilerDiagnosticArtifactPathResolver
    {
        public string? ResolvePath(CompilerOptions options, string artifactName) => path;
    }

    private sealed class LogPaths(string? path) : ICompilerDiagnosticLogPathResolver
    {
        public string? Resolve(CompilerOptions options) => path;
    }

    private sealed class RecordingJson : ICompilerDiagnosticJsonArtifactWriter
    {
        public List<string> Paths { get; } = [];

        public void WriteJson<T>(string path, T value, JsonTypeInfo<T> typeInfo) => Paths.Add(path);
    }
}
