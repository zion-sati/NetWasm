// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;

namespace NetWasm.Hosting.Build.HotReload;

// A program's module has what the compiler says about its build beside it, and the patches there are.
internal sealed class HotReloadProgramReader : IHotReloadProgramReader
{
    private const string BuildSuffix = ".hot-reload.json";
    private const string PatchSuffix = ".patch.wasm";
    private const string LoadPatchSuffix = ".load.wasm";

    public IReadOnlyList<HotReloadProgram> Read(IReadOnlyList<HotReloadSiteFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        return [.. files.Where(static file => File.Exists(file.SourcePath + BuildSuffix)).Select(static file =>
        {
            var build = JsonSerializer.Deserialize(
                File.ReadAllBytes(file.SourcePath + BuildSuffix), HotReloadJsonContext.Default.HotReloadBuild)!;
            return new HotReloadProgram(file, build, Existing(file.SourcePath + PatchSuffix), Existing(file.SourcePath + LoadPatchSuffix));
        })];
    }

    private static string? Existing(string path) => File.Exists(path) ? path : null;
}
