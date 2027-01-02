// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class LoadedCompilerNoteReader(ILoadedCompilerNoteFileReader files) : ILoadedCompilerNoteReader
{
    private readonly ILoadedCompilerNoteFileReader _files = files ?? throw new ArgumentNullException(nameof(files));

    public LoadedCompilerNote? Read(string path) => _files.Read(path)?.Note;
}
