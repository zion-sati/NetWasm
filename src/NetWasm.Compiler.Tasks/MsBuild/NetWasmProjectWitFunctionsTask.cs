// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.ComponentModel;
using NetWasm.Compiler.Tasks.Composition;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Compiler.Tasks.MsBuild;

public sealed class NetWasmProjectWitFunctionsTask : Microsoft.Build.Utilities.Task
{
    private readonly IWitFunctionProjectionSessionFactory _sessions;
    private readonly IWitWorkerContractWriter _workerContracts;

    public NetWasmProjectWitFunctionsTask()
        : this(
            CompilerTaskComposition.CreateWitFunctionProjectionSessionFactory(),
            CompilerTaskComposition.CreateWitWorkerContractWriter())
    {
    }

    internal NetWasmProjectWitFunctionsTask(
        IWitFunctionProjectionSessionFactory sessions,
        IWitWorkerContractWriter workerContracts)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _workerContracts = workerContracts ??
            throw new ArgumentNullException(nameof(workerContracts));
    }

    [Required] public string WasmToolsNodePath { get; set; } = string.Empty;
    [Required] public string WasmToolsCommandPath { get; set; } = string.Empty;
    [Required] public string WasmToolsModulePath { get; set; } = string.Empty;
    // The host tools' native wasm-tools of the same release, run in place of the WASI one.
    public string NativeWasmToolsPath { get; set; } = string.Empty;
    [Required] public string WitPath { get; set; } = string.Empty;
    public string World { get; set; } = string.Empty;
    public string ApplicationWitPath { get; set; } = string.Empty;
    public string ApplicationWorld { get; set; } = string.Empty;
    public string SourceWorkerWorld { get; set; } = string.Empty;
    public string WorkerContractPath { get; set; } = string.Empty;

    [Output] public ITaskItem[] RequiredImports { get; private set; } = [];
    [Output] public ITaskItem[] RequiredImportModules { get; private set; } = [];
    [Output] public ITaskItem[] Exports { get; private set; } = [];
    [Output] public ITaskItem[] WorkerExports { get; private set; } = [];

    public override bool Execute()
    {
        RequiredImports = [];
        RequiredImportModules = [];
        Exports = [];
        WorkerExports = [];
        try
        {
            using var session = _sessions.Create(
                CompilerTaskComposition.CreateWasmToolsCommand(
                WasmToolsNodePath,
                WasmToolsCommandPath,
                WasmToolsModulePath,
                NativeWasmToolsPath));
            var result = session.Project(
                WitPath,
                NullIfEmpty(World),
                NullIfEmpty(ApplicationWitPath),
                NullIfEmpty(ApplicationWorld),
                NullIfEmpty(SourceWorkerWorld));
            if (!string.IsNullOrWhiteSpace(WorkerContractPath))
            {
                _workerContracts.Write(
                    Path.GetFullPath(WorkerContractPath),
                    result.WorkerContract);
                WorkerExports = [.. result.WorkerContract.Exports.Select(
                    CreateWorkerFunctionItem)];
            }
            RequiredImports = [.. result.Imports.Select(CreateFunctionItem)];
            RequiredImportModules = [.. result.ImportModules.Select(module =>
                LiteralItem.Of(module))];
            Exports = [.. result.Exports.Select(CreateFunctionItem)];
            return true;
        }
        catch (CompilerException exception)
        {
            Log.LogError(exception.Diagnostic.ToString());
            return false;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK138: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }

    private static TaskItem CreateFunctionItem(WitInterfaceFunction function)
    {
        var item = LiteralItem.Of($"{function.Interface}/{function.Name}");
        item.SetText("Interface", function.Interface);
        item.SetText("Name", function.Name);
        item.SetText("Parameters", JsonSerializer.Serialize(
            function.Parameters,
            TaskJsonContext.Metadata.ImmutableArrayString));
        item.SetText("Results", JsonSerializer.Serialize(
            function.Results,
            TaskJsonContext.Metadata.ImmutableArrayString));
        return item;
    }

    private static TaskItem CreateWorkerFunctionItem(WitWorkerExport function)
    {
        var item = LiteralItem.Of(function.Operation);
        item.SetText("Name", function.Operation);
        return item;
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
