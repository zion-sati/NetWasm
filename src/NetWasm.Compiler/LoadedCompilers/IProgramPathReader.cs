// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IProgramPathReader
{
    // Null if the process runs and its program can't be told. Throws InvalidOperationException if it has none, as one that ended.
    string? Read(Process process);
}
