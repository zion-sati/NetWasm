// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Hosting.Build.Environment;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.MsBuild;

/// <summary>
/// Bundles the shared JavaScript runtime the project's browser hosts import.
/// Every project of a release writes the same files, so a page and its
/// workers download one copy.
/// </summary>
public sealed class NetWasmBuildJavaScriptRuntimeTask : Microsoft.Build.Utilities.Task
{
    private readonly IJavaScriptBundler _bundler;
    private readonly IJavaScriptFacadeWriter _facades;
    private readonly IJavaScriptRuntimeManifestReader _manifests;

    public NetWasmBuildJavaScriptRuntimeTask()
        : this(new ProcessJavaScriptBundler(), new JavaScriptFacadeWriter(), new JavaScriptRuntimeManifestReader())
    {
    }

    internal NetWasmBuildJavaScriptRuntimeTask(
        IJavaScriptBundler bundler,
        IJavaScriptFacadeWriter facades,
        IJavaScriptRuntimeManifestReader manifests)
    {
        _bundler = bundler ?? throw new ArgumentNullException(nameof(bundler));
        _facades = facades ?? throw new ArgumentNullException(nameof(facades));
        _manifests = manifests ?? throw new ArgumentNullException(nameof(manifests));
    }

    [Required] public string NodePath { get; set; } = string.Empty;
    [Required] public string CommandPath { get; set; } = string.Empty;
    [Required] public string HostingJavaScriptRoot { get; set; } = string.Empty;
    [Required] public string OutputDirectory { get; set; } = string.Empty;
    public bool Minify { get; set; }

    [Output] public string ManifestPath { get; private set; } = string.Empty;

    public override bool Execute()
    {
        ManifestPath = string.Empty;
        try
        {
            var root = Path.GetFullPath(OutputDirectory);
            var output = Path.Combine(root, Minify ? "minified" : "readable");
            var manifest = Path.Combine(output, "runtime.json");
            // The runtime is the same for every build of a release, so it is bundled again only
            // when Node, the bundler or the hosting JavaScript changed.
            var inputs = Path.Combine(output, ".netwasm-runtime-inputs");
            var stamp = FileTreeStamp.Compute(
                [typeof(NetWasmBuildJavaScriptRuntimeTask).Assembly.ManifestModule.ModuleVersionId.ToString("N"),
                    Minify ? "minified" : "readable"],
                [Path.GetFullPath(NodePath), Path.GetDirectoryName(Path.GetFullPath(CommandPath)),
                    Path.GetFullPath(HostingJavaScriptRoot)]);
            if (File.Exists(manifest) && File.Exists(inputs) && File.ReadAllText(inputs) == stamp)
            {
                _manifests.Read(manifest);
                ManifestPath = manifest;
                return true;
            }
            var facades = Path.Combine(root, "facades");
            _facades.Write(facades, Path.GetFullPath(HostingJavaScriptRoot));
            // Each build replaces the files, so no runtime of an earlier build
            // can be published beside the current one.
            if (Directory.Exists(output))
            {
                Directory.Delete(output, recursive: true);
            }
            _bundler.BundleRuntime(new(
                Path.GetFullPath(NodePath),
                Path.GetFullPath(CommandPath),
                facades,
                output,
                Minify));
            _manifests.Read(manifest);
            File.WriteAllText(inputs, stamp);
            ManifestPath = manifest;
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK091: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}
