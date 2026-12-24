// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Toolchain.Manifest;
using NetWasm.Toolchain.Prerequisites;
using NetWasm.Toolchain.Resolution;

namespace NetWasm.Hosting.Build.Environment;

public sealed class ToolchainPackagePathResolver : IToolchainPackagePathResolver
{
    private readonly IFilePresenceChecker _files;
    private readonly IToolchainManifestReader _manifests;
    private readonly IToolchainPathResolversFactory _resolvers;
    private readonly IToolchainPackageIdentityVerifier _identities;

    internal ToolchainPackagePathResolver(
        IFilePresenceChecker files,
        IToolchainManifestReader manifests,
        IToolchainPathResolversFactory resolvers,
        IToolchainPackageIdentityVerifier identities)
    {
        _files = files ?? throw new ArgumentNullException(nameof(files));
        _manifests = manifests ?? throw new ArgumentNullException(nameof(manifests));
        _resolvers = resolvers ?? throw new ArgumentNullException(nameof(resolvers));
        _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    }

    public ToolchainPackagePaths Resolve(
        string packageRoot,
        ResolvedHostExecutable node,
        ValidatedHostToolCompatibility nodeCompatibility)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageRoot);
        if (!Path.IsPathFullyQualified(packageRoot))
        {
            throw new ArgumentException(
                "The Toolchain package root must be absolute.",
                nameof(packageRoot));
        }
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(nodeCompatibility);

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(packageRoot));
        var manifestPath = Path.Combine(root, "tools", "toolchain-manifest.json");
        if (!_files.Exists(manifestPath))
        {
            throw new ToolchainAssetMissingException(manifestPath);
        }

        var manifest = _manifests.Read(manifestPath);
        var resolvers = _resolvers.Create(root, manifest);
        var wasmTools = resolvers.WasmTools.Resolve(node, nodeCompatibility);
        var raw = resolvers.RawInspection.Resolve(node, nodeCompatibility);
        var jco = resolvers.Jco.Resolve(node, nodeCompatibility);
        var bundle = resolvers.HostingBundle.Resolve(node, nodeCompatibility);
        var witPackages = resolvers.WitPackages.Resolve();
        var timeZones = resolvers.TimeZones.Resolve();
        var paths = new ToolchainPackagePaths(
            manifest.PackageId,
            manifest.PackageVersion,
            manifestPath,
            witPackages,
            wasmTools,
            raw,
            jco,
            bundle,
            timeZones);
        _identities.Verify(manifest, paths);
        return paths;
    }
}
