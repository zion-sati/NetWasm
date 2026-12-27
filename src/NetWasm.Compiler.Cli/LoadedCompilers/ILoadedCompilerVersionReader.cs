// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface ILoadedCompilerVersionReader
{
    /// <summary>Of an nwc in the environment of this process, for a compile with the arguments.</summary>
    LoadedCompilerVersions Read(CompilerProgram program, NwcArguments arguments);
}
