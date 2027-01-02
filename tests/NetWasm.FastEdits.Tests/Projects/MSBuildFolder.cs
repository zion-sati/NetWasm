// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Tests.Projects;

internal static class MSBuildFolder
{
    // In a build the library runs within MSBuild and knows it.
    public static void Use() => Environment.SetEnvironmentVariable("MSBUILD_EXE_PATH", Path.GetFullPath(Path.Combine(TestFolder.CompilerFolder, "../../MSBuild.dll")));
}
