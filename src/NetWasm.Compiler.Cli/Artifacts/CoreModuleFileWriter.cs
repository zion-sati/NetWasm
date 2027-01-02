// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.Artifacts;

// A build that gives its changes as a load patch leaves the module there is, so what is made from that one stays current too.
internal sealed class CoreModuleFileWriter(IBinaryFileWriter binaryFiles, IFileDeleter files) : ICoreModuleFileWriter
{
    public const string LoadPatchSuffix = ".load.wasm";

    private readonly IBinaryFileWriter _binaryFiles = binaryFiles ?? throw new ArgumentNullException(nameof(binaryFiles));
    private readonly IFileDeleter _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Write(string coreModulePath, ManagedModuleCompilation compilation)
    {
        ArgumentNullException.ThrowIfNull(coreModulePath);
        ArgumentNullException.ThrowIfNull(compilation);
        if (compilation.LoadPatch is { } patch)
        {
            _binaryFiles.Write(coreModulePath + LoadPatchSuffix, patch.Module);
            return;
        }
        _files.Delete(coreModulePath + LoadPatchSuffix);
        _binaryFiles.Write(coreModulePath, compilation.CoreModule);
    }
}
