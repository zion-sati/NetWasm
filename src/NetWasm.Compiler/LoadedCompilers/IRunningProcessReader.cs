// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IRunningProcessReader
{
    // Null only if no process has the number. What this user may not know of one that runs is null in it.
    RunningProcess? Read(int id);
}
