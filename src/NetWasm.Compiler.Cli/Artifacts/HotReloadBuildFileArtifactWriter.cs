// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text.Json;

namespace NetWasm.Compiler.Cli.Artifacts;

// Which build the core module and its patches are of goes beside them as <module>.hot-reload.json. Whoever reads that file may
// rely on the module and the patches being there, so it is removed before them and written after them.
internal sealed class HotReloadBuildFileArtifactWriter(
    ICompilerArtifactWriter artifacts, ITextFileWriter textFiles, IFileDeleter files) : ICompilerArtifactWriter
{
    private readonly ICompilerArtifactWriter _artifacts = artifacts ?? throw new ArgumentNullException(nameof(artifacts));
    private readonly ITextFileWriter _textFiles = textFiles ?? throw new ArgumentNullException(nameof(textFiles));
    private readonly IFileDeleter _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Write(CompilerArtifactWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var path = request.CoreModulePath + HotReloadBuildFile.Suffix;
        _files.Delete(path);
        _artifacts.Write(request);
        if (request.Compilation.HotReloadBuild is not { } build) return;
        var content = new HotReloadBuildFile(build.Program, build.Id, request.Compilation.LoadPatch?.Base ?? build.Id, build.From, request.Compilation.RestartReason);
        _textFiles.Write(path, JsonSerializer.Serialize(content, CliJsonContext.Default.HotReloadBuildFile));
    }
}
