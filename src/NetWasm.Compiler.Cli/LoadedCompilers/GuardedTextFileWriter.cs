// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class GuardedTextFileWriter(ITextFileWriter files, IProjectFilesGuard guard) : ITextFileWriter
{
    private readonly ITextFileWriter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IProjectFilesGuard _guard = guard ?? throw new ArgumentNullException(nameof(guard));

    public void Write(string path, string content)
    {
        _guard.Check();
        _files.Write(path, content);
    }
}
