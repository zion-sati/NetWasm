// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface ILoadedCompilerEnder
{
    // Null once no loaded compiler that the file names writes the project's files. Otherwise why nobody else may write them now.
    // One that this user may not end is waited for, and told of when that takes more than a moment.
    string? End(string notePath, Action<RunningProcess> waits);
}
