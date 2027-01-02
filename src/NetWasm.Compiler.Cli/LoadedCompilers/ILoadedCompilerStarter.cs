// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface ILoadedCompilerStarter
{
    // Starts one for the project of the compile, or none: a build goes on without.
    void Start(NwcArguments arguments, string notePath, string serverPath);
}
