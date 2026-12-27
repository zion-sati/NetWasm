// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IFileLockFactory
{
    // Null if another process has it. The file can be gone as soon as it is locked.
    IFileLock? Create(string path);
}
