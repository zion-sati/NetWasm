// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Cli.Artifacts;

internal sealed class CompilerCallbackObjectWriter(IBinaryFileWriter binaryFiles, IFileDeleter files) : ICompilerCallbackObjectWriter
{
    private readonly IBinaryFileWriter _binaryFiles = binaryFiles ?? throw new ArgumentNullException(nameof(binaryFiles));
    private readonly IFileDeleter _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Write(string path, WasmNativeCallbackSupportArtifact? support)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (support is null)
        {
            _files.Delete(path);
            return;
        }
        _binaryFiles.Write(path, support.ObjectBytes);
    }
}
