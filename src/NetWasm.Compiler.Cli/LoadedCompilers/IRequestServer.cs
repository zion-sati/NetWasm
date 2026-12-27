// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IRequestServer
{
    // Answers one client. False if the loaded compiler has to end.
    bool Serve(Stream client, LoadedCompilerStart start, LoadedCompilerVersions versions);
}
