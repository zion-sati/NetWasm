// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IRequestReader
{
    // What a client says next, or null if it says nothing useful within the time or is gone.
    LoadedCompilerRequest? Read(Stream client, TimeSpan limit);
}
