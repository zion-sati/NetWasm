// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IProjectFolderChecker
{
    /// <summary>Whether a request compiles the project that is in a folder now.</summary>
    bool Check(string folder);
}
