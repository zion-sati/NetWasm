// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.Artifacts;

// A hot-reload build's patch goes beside the core module as <module>.patch.wasm. The one before it is removed first, so
// a program is never given the patch of another edit: no file means the edit needs a new start.
internal sealed class PatchFileArtifactWriter(ICompilerArtifactWriter artifacts, IBinaryFileWriter binaryFiles, IFileDeleter files) :
    ICompilerArtifactWriter
{
    private readonly ICompilerArtifactWriter _artifacts = artifacts ?? throw new ArgumentNullException(nameof(artifacts));
    private readonly IBinaryFileWriter _binaryFiles = binaryFiles ?? throw new ArgumentNullException(nameof(binaryFiles));
    private readonly IFileDeleter _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Write(CompilerArtifactWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var path = request.CoreModulePath + ".patch.wasm";
        _files.Delete(path);
        _artifacts.Write(request);
        if (request.Compilation.Patch is { } patch) _binaryFiles.Write(path, patch);
    }
}
