// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Toolchain.Manifest;

namespace NetWasm.Hosting.Build.Environment;

internal interface IToolchainPackageIdentityVerifier
{
    // Throws InvalidDataException unless every resolved part names the package and version the manifest does.
    void Verify(PinnedToolchainManifest manifest, ToolchainPackagePaths paths);
}

internal sealed class ToolchainPackageIdentityVerifier : IToolchainPackageIdentityVerifier
{
    public void Verify(PinnedToolchainManifest manifest, ToolchainPackagePaths paths)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(paths);
        ReadOnlySpan<(string Id, string Version)> assets =
        [
            (paths.WasmTools.PackageId, paths.WasmTools.PackageVersion),
            (paths.RawInspection.PackageId, paths.RawInspection.PackageVersion),
            (paths.Jco.PackageId, paths.Jco.PackageVersion),
            (paths.HostingBundle.PackageId, paths.HostingBundle.PackageVersion),
            (paths.WitPackages.PackageId, paths.WitPackages.PackageVersion),
        ];
        foreach (var asset in assets)
        {
            if (!Matches(asset))
            {
                throw new InvalidDataException(
                    "Resolved Toolchain assets do not share the manifest package identity.");
            }
        }
        if (!Matches((paths.TimeZones.PackageId, paths.TimeZones.PackageVersion)))
        {
            throw new InvalidDataException(
                "The Toolchain time zone source must belong to one Toolchain package identity.");
        }

        bool Matches((string Id, string Version) part) =>
            string.Equals(manifest.PackageId, part.Id, StringComparison.Ordinal) &&
            string.Equals(manifest.PackageVersion, part.Version, StringComparison.Ordinal);
    }
}
