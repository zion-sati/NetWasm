// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface ILoadedCompilerCaller
{
    // Its answer, or null: it does not accept the request within the first time, or ends or is silent for the second.
    LoadedCompilerAnswer? Call(LoadedCompilerNote compiler, LoadedCompilerRequest request, TimeSpan accepts, TimeSpan answers);
}
