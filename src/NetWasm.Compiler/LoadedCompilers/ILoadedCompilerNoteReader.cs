// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface ILoadedCompilerNoteReader
{
    // Null if there is no file that this user may read, or none that a loaded compiler's start can have written.
    LoadedCompilerNote? Read(string path);
}
