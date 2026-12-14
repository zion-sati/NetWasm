// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.Composition;

namespace NetWasm.Compiler.Tasks.MsBuild;

// After compilation, every module a reachable [JSImport] names must be supplied: by a bundled
// NetWasmJavaScriptModule item (the app's own, a project reference's or a package's), a module the host passes to
// open() and the app declares HostSupplied, a generated worker client, or a NetWasmImportModule declaration.
// Otherwise the build fails here, naming each missing module and the assemblies that import it, instead of the
// program failing later at open().
public sealed class NetWasmValidateJavaScriptModuleSupplyTask : Microsoft.Build.Utilities.Task
{
    private readonly IHostInteropManifestReader _manifests;

    public NetWasmValidateJavaScriptModuleSupplyTask()
        : this(CompilerTaskComposition.CreateHostInteropManifestReader())
    {
    }

    internal NetWasmValidateJavaScriptModuleSupplyTask(IHostInteropManifestReader manifests)
    {
        _manifests = manifests ?? throw new ArgumentNullException(nameof(manifests));
    }

    [Required]
    public string ManifestPath { get; set; } = string.Empty;

    [Required]
    public string Target { get; set; } = string.Empty;

    // The project's NetWasmJavaScriptModule items, after its references' and packages' have joined them.
    public ITaskItem[] Modules { get; set; } = [];

    // NetWasmImportModule items: modules declared as supplied at run time.
    public ITaskItem[] DeclaredImportModules { get; set; } = [];

    public override bool Execute()
    {
        HostInteropManifest manifest;
        try
        {
            manifest = _manifests.Read(ManifestPath, Target);
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK060: {TaskFailureText.Describe(exception)}");
            return false;
        }

        var supplied = new HashSet<string>(StringComparer.Ordinal);
        foreach (var module in Modules)
        {
            var name = module.GetMetadata("Module");
            supplied.Add(name.Length != 0 ? name : module.ItemSpec);
        }
        foreach (var module in DeclaredImportModules)
        {
            supplied.Add(module.ItemSpec);
        }

        var missing = manifest.Imports
            .Where(import => import.Module != RuntimeAbi.HostModule && !supplied.Contains(import.Module))
            .GroupBy(import => import.Module, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal);
        foreach (var group in missing)
        {
            var assemblies = group
                .Select(import => import.DeclaringAssembly)
                .Where(assembly => !string.IsNullOrEmpty(assembly))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToArray();
            var importers = assemblies.Length == 0
                ? "A reachable [JSImport]"
                : $"[JSImport] methods in {string.Join(", ", assemblies.Select(assembly => $"'{assembly}'"))}";
            Log.LogError(
                $"NWSDK108: {importers} import module '{group.Key}', which nothing supplies. Add a " +
                "NetWasmJavaScriptModule item for it, reference the project or package that ships it, or, if the " +
                $"host passes it to open(), declare it: <NetWasmJavaScriptModule Include=\"{group.Key}\" HostSupplied=\"true\" />.");
        }
        return !Log.HasLoggedErrors;
    }
}
