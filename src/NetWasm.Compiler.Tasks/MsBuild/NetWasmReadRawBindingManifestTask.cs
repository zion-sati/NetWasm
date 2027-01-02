// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Compiler.Tasks.MsBuild;

public sealed class NetWasmReadRawBindingManifestTask : Microsoft.Build.Utilities.Task
{
    private readonly IRawBindingManifestReader _reader;

    public NetWasmReadRawBindingManifestTask() : this(new RawBindingManifestReader()) { }

    internal NetWasmReadRawBindingManifestTask(IRawBindingManifestReader reader)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    }

    [Required] public string ManifestPath { get; set; } = string.Empty;
    [Required] public string Target { get; set; } = string.Empty;
    [Output] public ITaskItem[] RequiredImports { get; private set; } = [];
    [Output] public ITaskItem[] RequiredImportModules { get; private set; } = [];
    // The declared import modules the final module imports from.
    [Output] public ITaskItem[] ImportModules { get; private set; } = [];

    public override bool Execute()
    {
        RequiredImports = [];
        RequiredImportModules = [];
        ImportModules = [];
        try
        {
            var manifest = _reader.Read(ManifestPath, Target);
            RequiredImports = [.. manifest.RequiredImports.Select(CreateFunctionItem)];
            RequiredImportModules =
            [
                .. manifest.RequiredImports.Select(item => item.Interface)
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .Select(item => LiteralItem.Of(item)),
            ];
            ImportModules = [.. manifest.ImportModules.Select(module => LiteralItem.Of(module))];
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK063: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }

    private static TaskItem CreateFunctionItem(WitInterfaceFunction function)
    {
        var item = LiteralItem.Of($"{function.Interface}/{function.Name}");
        item.SetText("Interface", function.Interface);
        item.SetText("Name", function.Name);
        item.SetText("Parameters", JsonSerializer.Serialize(function.Parameters, TaskJsonContext.Metadata.ImmutableArrayString));
        item.SetText("Results", JsonSerializer.Serialize(function.Results, TaskJsonContext.Metadata.ImmutableArrayString));
        return item;
    }
}
