// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface ICompilerProgramDescriber
{
    // What tells this nwc from another one.
    IEnumerable<string> Describe(CompilerProgram program);
}
