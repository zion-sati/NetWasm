// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Toolchain.Manifest;
using NetWasm.Toolchain.Resolution;

namespace NetWasm.Hosting.Build.Environment;

// What finds each part of one Toolchain package.
internal sealed record ToolchainPathResolvers(
    IWasmToolsToolchainPathResolver WasmTools,
    IRawInspectionToolchainPathResolver RawInspection,
    IJcoToolchainPathResolver Jco,
    IHostingBundleToolchainPathResolver HostingBundle,
    IWitPackagePathResolver WitPackages,
    ITimeZoneSourcePathResolver TimeZones);

internal interface IToolchainPathResolversFactory
{
    ToolchainPathResolvers Create(string packageRoot, PinnedToolchainManifest manifest);
}

internal sealed class ToolchainPathResolversFactory(
    IFilePresenceChecker files,
    IArtifactDigestVerifier digests,
    IJcoClosureIntegrityVerifier jcoClosure,
    IHostingBundleClosureIntegrityVerifier bundleClosure) : IToolchainPathResolversFactory
{
    private readonly IFilePresenceChecker _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IArtifactDigestVerifier _digests = digests ?? throw new ArgumentNullException(nameof(digests));
    private readonly IJcoClosureIntegrityVerifier _jcoClosure = jcoClosure ?? throw new ArgumentNullException(nameof(jcoClosure));
    private readonly IHostingBundleClosureIntegrityVerifier _bundleClosure =
        bundleClosure ?? throw new ArgumentNullException(nameof(bundleClosure));

    public ToolchainPathResolvers Create(string packageRoot, PinnedToolchainManifest manifest)
    {
        var assets = new PinnedPlatformAssetPathResolver(packageRoot, manifest, _files, _digests);
        return new(
            new WasmToolsToolchainPathResolver(assets),
            new RawInspectionToolchainPathResolver(assets),
            new JcoToolchainPathResolver(packageRoot, assets, _jcoClosure),
            new HostingBundleToolchainPathResolver(packageRoot, assets, _bundleClosure),
            new WitPackagePathResolver(assets),
            new TimeZoneSourcePathResolver(packageRoot, assets));
    }
}
