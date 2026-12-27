// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.Composition;
using NetWasm.Hosting.Build.Deployment;
using NetWasm.Hosting.Deployment;
using NetWasm.Hosting.Build;
using NetWasm.Hosting.Build.Digests;

namespace NetWasm.Hosting.Build.MsBuild;

public sealed class NetWasmWriteDeploymentTask : Microsoft.Build.Utilities.Task
{
    private readonly IDeploymentBuildWriter _writer;
    private readonly IFileDigestKeeper _digests;

    public NetWasmWriteDeploymentTask()
    {
        var digests = FileDigestReaderFactory.Create(() => FileDigestNotesPath);
        _writer = HostingBuildComposition.CreateDeploymentBuildWriter(digests);
        _digests = digests;
    }

    internal NetWasmWriteDeploymentTask(IDeploymentBuildWriter writer, IFileDigestKeeper digests)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
        _digests = digests ?? throw new ArgumentNullException(nameof(digests));
    }

    [Required] public string ManifestPath { get; set; } = string.Empty;
    [Required] public string DeploymentRoot { get; set; } = string.Empty;
    [Required] public string SemanticBuildId { get; set; } = string.Empty;
    [Required] public string DeploymentKind { get; set; } = string.Empty;
    [Required] public string Profile { get; set; } = string.Empty;
    [Required] public string Target { get; set; } = string.Empty;
    [Required] public string FeatureSet { get; set; } = string.Empty;
    [Required] public string ExecutionContract { get; set; } = string.Empty;
    [Required] public string SdkVersion { get; set; } = string.Empty;
    [Required] public string CompilerVersion { get; set; } = string.Empty;
    [Required] public string RuntimeVersion { get; set; } = string.Empty;
    [Required] public string RuntimeAbiVersion { get; set; } = string.Empty;
    [Required] public string HostingVersion { get; set; } = string.Empty;
    [Required] public string ToolchainVersion { get; set; } = string.Empty;
    [Required] public ITaskItem[] Artifacts { get; set; } = [];
    public ITaskItem[] RuntimeFeatures { get; set; } = [];
    public ITaskItem[] RequiredImportModules { get; set; } = [];
    public ITaskItem[] RequiredImports { get; set; } = [];
    public ITaskItem[] Exports { get; set; } = [];
    // False to write only the manifest, for a site that serves the artifacts from where they are.
    public bool CopyArtifacts { get; set; } = true;
    // Where this build notes the digests of the files it read, so that the next one reads only those that changed; nothing for
    // a build that notes none.
    public string? FileDigestNotesPath { get; set; }

    [Output] public string BuildFingerprint { get; private set; } = string.Empty;
    [Output] public string ManifestSha256 { get; private set; } = string.Empty;
    // The manifest's artifacts, each with its RelativePath, Role, Sha256 and Size in bytes.
    [Output] public ITaskItem[] PublishedFiles { get; private set; } = [];

    public override bool Execute()
    {
        BuildFingerprint = string.Empty;
        ManifestSha256 = string.Empty;
        PublishedFiles = [];
        try
        {
            var result = _writer.Write(new(
                Path.GetFullPath(ManifestPath),
                Path.GetFullPath(DeploymentRoot),
                SemanticBuildId,
                ParseKind(DeploymentKind),
                Profile,
                Target,
                FeatureSet,
                ExecutionContract,
                new(SdkVersion, CompilerVersion, RuntimeVersion, RuntimeAbiVersion,
                    HostingVersion, ToolchainVersion),
                [.. RuntimeFeatures.Select(item => item.ItemSpec)],
                [.. Artifacts.Select(CreateArtifact)],
                [.. RequiredImportModules.Select(RequireVersion)],
                [.. RequiredImports.Select(CreateFunction)],
                [.. Exports.Select(CreateFunction)])
            {
                CopyArtifacts = CopyArtifacts,
            });
            BuildFingerprint = result.Manifest.BuildFingerprint;
            ManifestSha256 = result.ManifestSha256;
            var sources = Artifacts.ToDictionary(
                item => item.GetMetadata("RelativePath").Replace('\\', '/'), item => item.GetMetadata("FullPath"), StringComparer.Ordinal);
            PublishedFiles = [.. result.Manifest.Artifacts.Select(artifact =>
                CreatePublishedFile(artifact, new FileInfo(sources[artifact.RelativePath]).Length))];
            _digests.Keep();
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK043: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }

    private static TaskItem CreatePublishedFile(DeploymentArtifact artifact, long size)
    {
        var item = new TaskItem(artifact.RelativePath);
        item.SetMetadata("RelativePath", artifact.RelativePath);
        item.SetMetadata("Role", artifact.Role);
        item.SetMetadata("Sha256", artifact.Sha256);
        item.SetMetadata("Size", size.ToString(CultureInfo.InvariantCulture));
        return item;
    }

    private static DeploymentKind ParseKind(string value) => value switch
    {
        "component" => Hosting.Deployment.DeploymentKind.Component,
        "raw" => Hosting.Deployment.DeploymentKind.Raw,
        "browser" => Hosting.Deployment.DeploymentKind.Browser,
        _ => throw new InvalidTaskInputException("DeploymentKind must be component, raw, or browser."),
    };

    private static string RequireVersion(ITaskItem importModule) => importModule.ItemSpec.Contains('@')
        ? importModule.ItemSpec
        : throw new InvalidTaskInputException(
            $"The program imports from '{importModule.ItemSpec}', which has no version, and a host provides imports by exact version. " +
            "Import through an interface of a WIT package that has a version, such as 'package example:reports@1.0.0;'.");

    private static DeploymentArtifactSource CreateArtifact(ITaskItem item)
    {
        var schemaText = item.GetMetadata("SchemaVersion");
        return new(
            Path.GetFullPath(item.ItemSpec),
            item.GetMetadata("RelativePath"),
            item.GetMetadata("Role"),
            item.GetMetadata("MediaType"),
            string.IsNullOrWhiteSpace(schemaText)
                ? null
                : int.Parse(schemaText, CultureInfo.InvariantCulture));
    }

    private static DeploymentFunction CreateFunction(ITaskItem item) => new(
        item.GetMetadata("Interface"),
        item.GetMetadata("Name"),
        ReadSignature(item.GetMetadata("Parameters")),
        ReadSignature(item.GetMetadata("Results")));

    private static ImmutableArray<string> ReadSignature(string json)
    {
        var values = JsonSerializer.Deserialize(json, HostingBuildJsonContext.Default.StringArray) ??
            throw new ArgumentException("Deployment function signatures must be JSON arrays.");
        if (values.Any(value => value is null))
        {
            throw new ArgumentException("Deployment function signatures cannot contain null.");
        }
        return [.. values];
    }
}
