// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO.Pipes;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IPipeCreator
{
    // One end of the pipe with that name, which no client has yet. The first one fails if there is a pipe with that name already.
    NamedPipeServerStream Create(string name, bool first);
}
