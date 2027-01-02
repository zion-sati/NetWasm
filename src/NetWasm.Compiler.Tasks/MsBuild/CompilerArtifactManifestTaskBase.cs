// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using MsBuildTask = Microsoft.Build.Utilities.Task;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Compiler.Tasks.MsBuild;

public abstract class CompilerArtifactManifestTaskBase : MsBuildTask
{
    [Required]
    public string InputAssemblyPath { get; set; } = string.Empty;

    [Required]
    public string ArtifactManifestPath { get; set; } = string.Empty;

    [Required]
    public string ProjectDirectory { get; set; } = string.Empty;

    public string Profile { get; set; } = "netwasm0.1";
    public string Target { get; set; } = "wasm32";
    public string FeatureSet { get; set; } = "none";
    public string SdkVersion { get; set; } = "unknown";
    public string CompilerVersion { get; set; } = "unknown";
    public string RuntimeAbiVersion { get; set; } = "unknown";
    public string RuntimeVersion { get; set; } = "unknown";
    public ITaskItem[] References { get; set; } = [];
    public ITaskItem[] MetadataReferences { get; set; } = [];
    public ITaskItem[] Sources { get; set; } = [];
    public string? GeneratedSourceRoot { get; set; }
    public string? RuntimeAbiManifestPath { get; set; }
    public string? CompilationIdentityPath { get; set; }
    public ITaskItem[] WitInputs { get; set; } = [];
    public ITaskItem[] Artifacts { get; set; } = [];

    [Output]
    public ITaskItem[] ResolvedArtifacts { get; protected set; } = [];

    [Output]
    public string SemanticBuildId { get; protected set; } = string.Empty;

    internal CompilerArtifactManifestTaskInput CreateManifestTaskInput(
        ImmutableArray<CompilerArtifactManifestTaskArtifact> additionalArtifacts = default) => new(
        ArtifactManifestPath,
        ProjectDirectory,
        Profile,
        Target,
        FeatureSet,
        SdkVersion,
        CompilerVersion,
        RuntimeAbiVersion,
        RuntimeVersion,
        InputAssemblyPath,
        References.ToImmutableArray(),
        Sources.ToImmutableArray(),
        RuntimeAbiManifestPath,
        additionalArtifacts.IsDefaultOrEmpty
            ? Artifacts.ToImmutableArray()
            : Artifacts.Concat(additionalArtifacts.Select(CreateInputTaskItem)).ToImmutableArray(),
        GeneratedSourceRoot,
        CompilationIdentityPath,
        WitInputs.ToImmutableArray(),
        MetadataReferences.ToImmutableArray());

    internal void SetResolvedArtifacts(CompilerArtifactManifestBuildResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        SemanticBuildId = result.Manifest.SemanticBuildId;
        ResolvedArtifacts = result.Artifacts
            .Select(static result => CreateTaskItem(result))
            .ToArray();
    }

    internal static CompilerArtifactManifestTaskArtifact
        CreateNativeCallbackSupportArtifact(string path) => new(
            path,
            CompilerArtifactKinds.NativeCallbackSupportObject,
            "application/wasm",
            "Never");

    private static TaskItem CreateTaskItem(CompilerArtifactResult result)
    {
        var item = LiteralItem.Of(result.FullPath);
        var artifact = result.ManifestArtifact;
        item.SetText("Kind", artifact.Kind);
        item.SetText("ManifestPath", artifact.Path);
        item.SetText("RelativePath", Path.GetFileName(result.FullPath));
        item.SetText("MediaType", artifact.MediaType);
        item.SetText("Digest", artifact.Sha256);
        item.SetText("SchemaVersion", artifact.SchemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture));
        item.SetText("WasmTarget", artifact.Target);
        item.SetText("Profile", artifact.Profile);
        item.SetText("SemanticBuildId", artifact.SemanticBuildId);
        item.SetText("CopyToPublishDirectory", result.CopyToPublishDirectory);
        return item;
    }

    private static TaskItem CreateInputTaskItem(CompilerArtifactManifestTaskArtifact artifact)
    {
        var item = LiteralItem.Of(artifact.Path);
        item.SetText("Kind", artifact.Kind);
        item.SetText("MediaType", artifact.MediaType);
        item.SetText("CopyToPublishDirectory", artifact.CopyToPublishDirectory);
        return item;
    }
}
