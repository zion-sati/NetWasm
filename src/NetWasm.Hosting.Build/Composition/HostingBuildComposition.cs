// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Hosting.Build.Environment;
using NetWasm.Hosting.Build.Deployment;
using NetWasm.Hosting.Build.Digests;
using NetWasm.Hosting.Build.Execution;
using NetWasm.Hosting.Deployment;
using NetWasm.Hosting.Execution;
using NetWasm.Toolchain.Manifest;
using NetWasm.Toolchain.Prerequisites;
using NetWasm.Toolchain.Resolution;

namespace NetWasm.Hosting.Build.Composition;

public static class HostingBuildComposition
{
    public static IDeploymentBuildWriter CreateDeploymentBuildWriter(IFileDigestReader digests)
    {
        var store = new BuildArtifactStore();
        var hashes = new Sha256ContentHasher();
        return new DeploymentBuildWriter(
            store,
            hashes,
            digests,
            new DeploymentManifestWriter(new DeploymentManifestValidator()));
    }

    public static ILocalExecutionDescriptorBuildWriter CreateLocalExecutionDescriptorBuildWriter()
    {
        return new LocalExecutionDescriptorBuildWriter(
            new BuildArtifactStore(),
            new ExecutionDescriptorWriter(new ExecutionDescriptorValidator()));
    }

    public static IExecutionRequestBuildWriter CreateExecutionRequestBuildWriter() =>
        new ExecutionRequestBuildWriter(
        new BuildArtifactStore(),
        new NetWasmExecutionRequestWriter(new NetWasmExecutionRequestValidator()));

    public static IHostingBuildEnvironmentResolver CreateEnvironmentResolver()
    {
        var convention = new HostExecutablePathConvention(
            Path.PathSeparator,
            OperatingSystem.IsWindows() ? ".exe" : string.Empty,
            OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal);
        var environment = new SystemHostEnvironmentVariableReader();
        var executableResolver = new HostExecutablePathResolver(
            environment,
            new FilePresenceChecker(),
            new SystemHostPathCanonicalizer(),
            convention);
        var registrations = Requirements()
            .Select(requirement => new HostToolCompatibilityValidatorRegistration(
                requirement.ToolId,
                new HostToolCompatibilityValidator(requirement)))
            .ToImmutableArray();
        return new HostingBuildEnvironmentResolver(
            executableResolver,
            new ProcessHostToolCompatibilityProbe(),
            new HostToolCompatibilityValidatorResolver(HostToolIds.Known, registrations),
            new ToolchainPackagePathResolver(
                new FilePresenceChecker(),
                new JsonToolchainManifestReader(),
                new ToolchainPathResolversFactory(
                    new FilePresenceChecker(),
                    new Sha256ArtifactDigestVerifier(),
                    new JcoClosureIntegrityVerifier(),
                    new HostingBundleClosureIntegrityVerifier()),
                new ToolchainPackageIdentityVerifier()),
            new HostToolsPackageResolver(
                new PhysicalHostToolsPackageFileReader(),
                new JsonHostToolsPackageManifestReader()),
            new HostToolsOverrideSelector(environment, executableResolver));
    }

    internal static ImmutableArray<HostToolCompatibilityRequirement> Requirements() =>
    [
        new(HostToolIds.Node, new Version(24, 0), null, []),
        new(HostToolIds.WasmLd, new Version(24, 0), null, []),
        new(HostToolIds.BinaryenWasmOpt, new Version(132, 0), new Version(133, 0), []),
        // Any release resolves; the resolver requires the toolchain's own.
        new(HostToolIds.WasmTools, new Version(1, 0), null, []),
    ];
}
