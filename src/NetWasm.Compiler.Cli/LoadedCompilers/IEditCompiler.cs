// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IEditCompiler
{
    // Whether the edit is compiled and kept. If not, the project's files are as they were.
    bool Compile(NwcArguments arguments, string notePath, string serverPath, IProjectFilesGuard guard);
}
