// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class GuardedUnitFileDeleter(IUnitFileDeleter files, IProjectFilesGuard guard) : IUnitFileDeleter
{
    private readonly IUnitFileDeleter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IProjectFilesGuard _guard = guard ?? throw new ArgumentNullException(nameof(guard));

    public void Delete(string path)
    {
        _guard.Check();
        _files.Delete(path);
    }
}
