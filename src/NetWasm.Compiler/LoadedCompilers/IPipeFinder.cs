// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IPipeFinder
{
    // Whether a process of any user listens on the pipe. False where that can't be told.
    bool IsThere(string name);
}
