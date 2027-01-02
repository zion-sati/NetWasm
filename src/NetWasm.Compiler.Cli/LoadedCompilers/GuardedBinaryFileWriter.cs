// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class GuardedBinaryFileWriter(IBinaryFileWriter files, IProjectFilesGuard guard) : IBinaryFileWriter
{
    private readonly IBinaryFileWriter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IProjectFilesGuard _guard = guard ?? throw new ArgumentNullException(nameof(guard));

    public void Write(string path, byte[] content)
    {
        _guard.Check();
        _files.Write(path, content);
    }
}
