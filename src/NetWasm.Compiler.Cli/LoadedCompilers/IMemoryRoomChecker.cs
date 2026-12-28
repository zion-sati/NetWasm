// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IMemoryRoomChecker
{
    // Whether this machine has the memory for a loaded compiler of this project now. The folder is that of the project's edits, if it has them.
    bool Check(string notePath, string? editFolder);
}
