// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IFileLocker
{
    // Null if another process has it for all of this time. Throws at once if the system refuses it for good. Nobody knows then
    // whether it is free.
    IFileLock? Lock(string path, TimeSpan limit);
}
