// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class GuardedUnitFileRestamper(IUnitFileRestamper files, IProjectFilesGuard guard) : IUnitFileRestamper
{
    private readonly IUnitFileRestamper _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IProjectFilesGuard _guard = guard ?? throw new ArgumentNullException(nameof(guard));

    public bool Restamp(string path, Guid from, Guid to)
    {
        _guard.Check();
        return _files.Restamp(path, from, to);
    }
}
