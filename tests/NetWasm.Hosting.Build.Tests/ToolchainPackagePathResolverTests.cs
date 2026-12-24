// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.Environment;
using NetWasm.Toolchain.Manifest;
using NetWasm.Toolchain.Prerequisites;
using NetWasm.Toolchain.Resolution;
using static NetWasm.Hosting.Build.Tests.ToolchainPackageFixtures;

namespace NetWasm.Hosting.Build.Tests;

// The package's manifest is read, its parts are resolved in order with the validated Node, and their identity is
// verified last.
public sealed class ToolchainPackagePathResolverTests
{
    [Fact]
    public void EveryPartIsResolvedInOrderAndThenVerified()
    {
        var package = new Package();

        var paths = package.Resolver().Resolve(Root + Path.DirectorySeparatorChar, Node, NodeCompatibility);

        Assert.Equal(Paths(), paths);
        Assert.Equal(
            [
                "exists " + ManifestPath, "read " + ManifestPath, "create " + Root, "wasm-tools", "raw", "jco", "bundle",
                "wit", "time zones", "verify",
            ],
            package.Steps);
    }

    [Fact]
    public void APackageWithoutAManifestIsMissing()
    {
        var package = new Package { HasManifest = false };

        var failure = Assert.Throws<ToolchainAssetMissingException>(
            () => package.Resolver().Resolve(Root, Node, NodeCompatibility));

        Assert.Contains(ManifestPath, failure.Message, StringComparison.Ordinal);
        Assert.Equal(["exists " + ManifestPath], package.Steps);
    }

    [Fact]
    public void TheRootMustBeAbsoluteAndTheNodeResolved()
    {
        var resolver = new Package().Resolver();

        Assert.Throws<ArgumentException>(() => resolver.Resolve(" ", Node, NodeCompatibility));
        Assert.Throws<ArgumentException>(() => resolver.Resolve("tools", Node, NodeCompatibility));
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(Root, null!, NodeCompatibility));
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(Root, Node, null!));
    }

    [Fact]
    public void EveryCollaboratorIsRequired()
    {
        var package = new Package();

        Assert.Throws<ArgumentNullException>(() => new ToolchainPackagePathResolver(null!, package, package, package));
        Assert.Throws<ArgumentNullException>(() => new ToolchainPackagePathResolver(package, null!, package, package));
        Assert.Throws<ArgumentNullException>(() => new ToolchainPackagePathResolver(package, package, null!, package));
        Assert.Throws<ArgumentNullException>(() => new ToolchainPackagePathResolver(package, package, package, null!));
    }

    // Every collaborator, recording its step.
    private sealed class Package :
        IFilePresenceChecker, IToolchainManifestReader, IToolchainPathResolversFactory, IToolchainPackageIdentityVerifier,
        IWasmToolsToolchainPathResolver, IRawInspectionToolchainPathResolver, IJcoToolchainPathResolver,
        IHostingBundleToolchainPathResolver, IWitPackagePathResolver, ITimeZoneSourcePathResolver
    {
        private readonly PinnedToolchainManifest _manifest = Manifest();
        private readonly ToolchainPackagePaths _paths = Paths();

        public List<string> Steps { get; } = [];

        public bool HasManifest { get; init; } = true;

        public ToolchainPackagePathResolver Resolver() => new(this, this, this, this);

        public bool Exists(string path) => Step("exists " + path, HasManifest);

        public PinnedToolchainManifest Read(string manifestPath) => Step("read " + manifestPath, _manifest);

        public ToolchainPathResolvers Create(string packageRoot, PinnedToolchainManifest manifest)
        {
            Assert.Same(_manifest, manifest);
            return Step("create " + packageRoot, new ToolchainPathResolvers(this, this, this, this, this, this));
        }

        public void Verify(PinnedToolchainManifest manifest, ToolchainPackagePaths paths)
        {
            Assert.Same(_manifest, manifest);
            Assert.Equal(_paths, paths);
            Steps.Add("verify");
        }

        WasmToolsToolchainPaths IWasmToolsToolchainPathResolver.Resolve(
            ResolvedHostExecutable nodeExecutable, ValidatedHostToolCompatibility nodeCompatibility) =>
            NodeStep("wasm-tools", nodeExecutable, nodeCompatibility, _paths.WasmTools);

        RawInspectionToolchainPaths IRawInspectionToolchainPathResolver.Resolve(
            ResolvedHostExecutable nodeExecutable, ValidatedHostToolCompatibility nodeCompatibility) =>
            NodeStep("raw", nodeExecutable, nodeCompatibility, _paths.RawInspection);

        JcoToolchainPaths IJcoToolchainPathResolver.Resolve(
            ResolvedHostExecutable nodeExecutable, ValidatedHostToolCompatibility nodeCompatibility) =>
            NodeStep("jco", nodeExecutable, nodeCompatibility, _paths.Jco);

        HostingBundleToolchainPaths IHostingBundleToolchainPathResolver.Resolve(
            ResolvedHostExecutable nodeExecutable, ValidatedHostToolCompatibility nodeCompatibility) =>
            NodeStep("bundle", nodeExecutable, nodeCompatibility, _paths.HostingBundle);

        WitPackagePaths IWitPackagePathResolver.Resolve() => Step("wit", _paths.WitPackages);

        TimeZoneSourcePaths ITimeZoneSourcePathResolver.Resolve() => Step("time zones", _paths.TimeZones);

        private T NodeStep<T>(
            string step, ResolvedHostExecutable node, ValidatedHostToolCompatibility compatibility, T result)
        {
            Assert.Same(Node, node);
            Assert.Same(NodeCompatibility, compatibility);
            return Step(step, result);
        }

        private T Step<T>(string step, T result)
        {
            Steps.Add(step);
            return result;
        }
    }
}
