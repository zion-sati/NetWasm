// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface ILoadedCompilerEnder
{
    // Null once no loaded compiler runs that the file names, or the process that does not end.
    RunningProcess? End(string notePath);
}
