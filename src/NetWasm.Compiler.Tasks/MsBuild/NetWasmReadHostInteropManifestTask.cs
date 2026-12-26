// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.Composition;

namespace NetWasm.Compiler.Tasks.MsBuild;

public sealed class NetWasmReadHostInteropManifestTask : Microsoft.Build.Utilities.Task
{
    private readonly IHostInteropManifestReader _manifests;

    public NetWasmReadHostInteropManifestTask()
        : this(CompilerTaskComposition.CreateHostInteropManifestReader())
    {
    }

    internal NetWasmReadHostInteropManifestTask(IHostInteropManifestReader manifests)
    {
        _manifests = manifests ?? throw new ArgumentNullException(nameof(manifests));
    }

    [Required]
    public string ManifestPath { get; set; } = string.Empty;

    [Required]
    public string Target { get; set; } = string.Empty;

    [Output]
    public ITaskItem[] Imports { get; private set; } = [];

    [Output]
    public ITaskItem[] Exports { get; private set; } = [];

    // The modules the program's JSHost.ImportAsync calls name: a host binds each whole, as the import hands the
    // program the module itself.
    [Output]
    public ITaskItem[] ModuleImports { get; private set; } = [];

    public override bool Execute()
    {
        Imports = [];
        Exports = [];
        ModuleImports = [];
        try
        {
            var manifest = _manifests.Read(ManifestPath, Target);
            Imports =
            [
                .. manifest.Imports
                    .Where(import => import.Module != RuntimeAbi.HostModule)
                    .Select(CreateImport),
            ];
            Exports = [.. manifest.Exports.Select(CreateExport)];
            ModuleImports =
            [
                .. manifest.ModuleImports
                    .Select(import => import.Module)
                    .OfType<string>()
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .Select(module => (ITaskItem)new TaskItem(module)),
            ];
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK060: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }

    private static TaskItem CreateImport(HostInteropImport import)
    {
        var item = CreateFunction(import.Name, import.Parameters, import.Result, import.AsyncReturn);
        item.SetMetadata("Module", import.Module);
        item.SetMetadata("Function", import.Function ?? import.Name);
        item.SetMetadata("DeclaringAssembly", import.DeclaringAssembly ?? string.Empty);
        return item;
    }

    private static TaskItem CreateExport(HostInteropExport export)
    {
        var item = CreateFunction(export.Name, export.Parameters, export.Result, export.AsyncReturn);
        item.SetMetadata("ParameterNames", JsonSerializer.Serialize(
            export.ParameterNames.IsDefault ? [] : export.ParameterNames, TaskJsonContext.Metadata.ImmutableArrayString));
        item.SetMetadata("NonNullableParameters", JsonSerializer.Serialize(
            export.NonNullableParameters.IsDefault ? [] : export.NonNullableParameters, TaskJsonContext.Metadata.ImmutableArrayBoolean));
        item.SetMetadata("NonNullableResult", export.NonNullableResult ? "true" : "false");
        return item;
    }

    private static TaskItem CreateFunction(
        string name,
        IReadOnlyCollection<string> parameters,
        string result,
        string? asyncReturn)
    {
        var item = new TaskItem(name);
        item.SetMetadata("Name", name);
        item.SetMetadata("Parameters", JsonSerializer.Serialize([.. parameters], TaskJsonContext.Metadata.StringArray));
        item.SetMetadata("Result", result);
        item.SetMetadata("AsyncReturn", asyncReturn ?? string.Empty);
        return item;
    }
}
