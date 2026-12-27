// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

internal static class HotReloadPaths
{
    // Where a site serves a program's patches: beside its module.
    public static string Patch(HotReloadProgram program) => program.Module.SitePath + ".patch.wasm";
    public static string LoadPatch(HotReloadProgram program) => program.Module.SitePath + ".load.wasm";
}
