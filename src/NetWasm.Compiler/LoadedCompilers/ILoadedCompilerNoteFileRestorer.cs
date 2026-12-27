// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface ILoadedCompilerNoteFileRestorer
{
    // Makes a deleted one anew, unless there is another by now.
    void Restore(string path, LoadedCompilerNoteFile file);
}
