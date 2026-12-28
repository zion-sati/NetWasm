// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface ILastMemoryChecker
{
    // Whether the number still says what a process of the project holds.
    bool Check(LastMemory last);
}
