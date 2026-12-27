// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli;

internal interface ICompileRequestReader
{
    // What a compile's command line asks for.
    CompileRequest Read(NwcArguments arguments);
}
