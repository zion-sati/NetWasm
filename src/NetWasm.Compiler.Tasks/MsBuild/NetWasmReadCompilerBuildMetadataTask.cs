// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.Composition;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Compiler.Tasks.MsBuild;

public sealed class NetWasmReadCompilerBuildMetadataTask : Microsoft.Build.Utilities.Task
{
    private readonly ICompilerBuildMetadataReader _metadata;

    public NetWasmReadCompilerBuildMetadataTask()
        : this(CompilerTaskComposition.CreateCompilerBuildMetadataReader())
    {
    }

    internal NetWasmReadCompilerBuildMetadataTask(
        ICompilerBuildMetadataReader metadata)
    {
        _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    }

    [Required]
    public string MetadataPath { get; set; } = string.Empty;

    [Output]
    public string Target { get; private set; } = string.Empty;

    [Output]
    public ITaskItem[] RuntimeFeatures { get; private set; } = [];

    [Output]
    public ITaskItem[] DeploymentRuntimeFeatures { get; private set; } = [];

    public override bool Execute()
    {
        Target = string.Empty;
        RuntimeFeatures = [];
        DeploymentRuntimeFeatures = [];
        try
        {
            var metadata = _metadata.Read(MetadataPath);
            Target = metadata.Target;
            RuntimeFeatures = [.. metadata.RuntimeFeatures.Select(feature => LiteralItem.Of(feature))];
            DeploymentRuntimeFeatures = [.. metadata.RuntimeFeatures
                .Where(feature => feature == NetWasmRuntimeFeatureIds.LocalTime)
                .Select(feature => LiteralItem.Of(feature))];
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK033: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}
