// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class GuardedUnitFileWriter(IUnitFileWriter files, IProjectFilesGuard guard) : IUnitFileWriter
{
    private readonly IUnitFileWriter _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IProjectFilesGuard _guard = guard ?? throw new ArgumentNullException(nameof(guard));

    public void Write(string path, Action<Stream> write)
    {
        _guard.Check();
        _files.Write(path, write);
    }
}
