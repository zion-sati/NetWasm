// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IEditVerdict
{
    // Whether the page gets what was just compiled. If not, the next edit follows the compile before it.
    bool Keeps(LoadedCompilerAnswer answer);
}
