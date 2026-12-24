// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.Environment;
using NetWasm.Toolchain.Manifest;
using NetWasm.Toolchain.Resolution;
using static NetWasm.Hosting.Build.Tests.ToolchainPackageFixtures;

namespace NetWasm.Hosting.Build.Tests;

public sealed class ToolchainPathResolversFactoryTests
{
    [Fact]
    public void ThePackagesPartsShareItsRootManifestAndChecks()
    {
        var checks = new Checks();
        var manifest = Manifest([.. ToolchainPlatformAssetIds.WitPackageClosure.Select(id => new PinnedPlatformAssetDescriptor
        {
            Id = id,
            Version = "1",
            RelativePath = "tools/" + id,
            Sha256 = new('a', 64),
        })]);

        var resolvers = Factory(checks).Create(Root, manifest);

        Assert.IsType<WasmToolsToolchainPathResolver>(resolvers.WasmTools);
        Assert.IsType<RawInspectionToolchainPathResolver>(resolvers.RawInspection);
        Assert.IsType<JcoToolchainPathResolver>(resolvers.Jco);
        Assert.IsType<HostingBundleToolchainPathResolver>(resolvers.HostingBundle);
        Assert.IsType<TimeZoneSourcePathResolver>(resolvers.TimeZones);
        Assert.Equal(
            Path.Combine(Root, "tools", ToolchainPlatformAssetIds.WitCompilerPackage),
            resolvers.WitPackages.Resolve().CompilerPath);
        Assert.Equal(ToolchainPlatformAssetIds.WitPackageClosure.Length, checks.Present.Count);
        Assert.Equal(checks.Present, checks.Verified);
    }

    [Fact]
    public void EveryCheckIsRequired()
    {
        var checks = new Checks();

        Assert.Throws<ArgumentNullException>(() => new ToolchainPathResolversFactory(null!, checks, checks, checks));
        Assert.Throws<ArgumentNullException>(() => new ToolchainPathResolversFactory(checks, null!, checks, checks));
        Assert.Throws<ArgumentNullException>(() => new ToolchainPathResolversFactory(checks, checks, null!, checks));
        Assert.Throws<ArgumentNullException>(() => new ToolchainPathResolversFactory(checks, checks, checks, null!));
    }

    private static ToolchainPathResolversFactory Factory(Checks checks) =>
        new(checks, checks, checks, checks);

    private sealed class Checks :
        IFilePresenceChecker, IArtifactDigestVerifier, IJcoClosureIntegrityVerifier, IHostingBundleClosureIntegrityVerifier
    {
        public List<string> Present { get; } = [];

        public List<string> Verified { get; } = [];

        public bool Exists(string path)
        {
            Present.Add(path);
            return true;
        }

        public void Verify(string artifactPath, string expectedSha256) => Verified.Add(artifactPath);
    }
}
