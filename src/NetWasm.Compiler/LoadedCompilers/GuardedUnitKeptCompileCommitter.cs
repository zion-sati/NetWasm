// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class GuardedUnitKeptCompileCommitter(IUnitKeptCompileCommitter files, IProjectFilesGuard guard) : IUnitKeptCompileCommitter
{
    private readonly IUnitKeptCompileCommitter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IProjectFilesGuard _guard = guard ?? throw new ArgumentNullException(nameof(guard));

    public void Commit(string location, UnitKeptCompile kept)
    {
        _guard.Check();
        _files.Commit(location, kept);
    }
}
