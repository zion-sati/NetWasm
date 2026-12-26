// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.Artifacts;

internal interface IHotReloadBuildFileReader
{
    /// <summary>The ID of the build that a core module's file of its hot-reload build names, or null without such a file.</summary>
    string? Read(string coreModulePath);
}
