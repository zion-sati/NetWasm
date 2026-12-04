// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace NetWasm.Compiler.Tasks.MsBuild;

// Merges a project's NetWasmJavaScriptModule items once its project references' and packages' have joined its own.
// One module name has one source: two bundled items for a name whose files differ fail, naming both owners and files.
// Items whose files are byte-identical are one module (a reference diamond, or a package that also ships its old
// hand-written targets), and the first is kept. Items that bundle no file (host-supplied declarations and generated
// worker clients) pass through unchanged.
public sealed class NetWasmMergeJavaScriptModulesTask : Microsoft.Build.Utilities.Task
{
    public ITaskItem[] Modules { get; set; } = [];

    // The owner named for an item that carries no NetWasmJavaScriptModuleOwner metadata: the project itself.
    [Required]
    public string ProjectOwner { get; set; } = string.Empty;

    [Output]
    public ITaskItem[] MergedModules { get; private set; } = [];

    public override bool Execute()
    {
        var merged = new List<ITaskItem>();
        var bundled = new Dictionary<string, (ITaskItem Item, string Path, byte[] Content)>(StringComparer.Ordinal);
        foreach (var module in Modules)
        {
            if (!IsBundled(module))
            {
                merged.Add(module);
                continue;
            }

            var name = module.GetMetadata("Module");
            var path = module.GetMetadata("FullPath");
            if (!bundled.TryGetValue(name, out var first))
            {
                bundled.Add(name, (module, path, Read(path)));
                merged.Add(module);
                continue;
            }

            if (string.Equals(first.Path, path, StringComparison.Ordinal) || first.Content.AsSpan().SequenceEqual(Read(path)))
            {
                continue;
            }

            Log.LogError(
                $"NWSDK109: module '{name}' is supplied by both {Owner(first.Item)} ({first.Path}) and " +
                $"{Owner(module)} ({path}), with different contents. A module name must have one source.");
        }
        MergedModules = [.. merged];
        return !Log.HasLoggedErrors;
    }

    private static bool IsBundled(ITaskItem module) =>
        !string.Equals(module.GetMetadata("HostSupplied"), "true", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(module.GetMetadata("NetWasmGeneratedWorkerClient"), "true", StringComparison.OrdinalIgnoreCase);

    // A missing file is reported where the build validates its items (NWSDK093); here it only compares unequal.
    private static byte[] Read(string path) => File.Exists(path) ? File.ReadAllBytes(path) : [];

    private string Owner(ITaskItem module)
    {
        var owner = module.GetMetadata("NetWasmJavaScriptModuleOwner");
        return $"'{(owner.Length != 0 ? owner : ProjectOwner)}'";
    }
}
