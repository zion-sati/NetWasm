// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class LoadedCompilerNoteFileDeleter(IFileAttempts attempts) : ILoadedCompilerNoteFileDeleter
{
    private readonly IFileAttempts _attempts = attempts ?? throw new ArgumentNullException(nameof(attempts));

    public bool Delete(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return _attempts.Try(() =>
        {
            // Its folder may be gone with it.
            if (File.Exists(path)) File.Delete(path);
        });
    }
}
