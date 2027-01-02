// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Hosting.Build.Environment;
using NetWasm.Toolchain.Manifest;
using NetWasm.Toolchain.Prerequisites;
using NetWasm.Toolchain.Resolution;

namespace NetWasm.Hosting.Build.Tests;

// The parts of one Toolchain package at a root, as its resolvers return them.
internal static class ToolchainPackageFixtures
{
    public const string Id = "NetWasm.Toolchain";
    public const string Version = "1.2.3";

    public static readonly string Root = Path.Combine(Path.GetTempPath(), "netwasm-toolchain-fixture");

    public static readonly string ManifestPath = Path.Combine(Root, "tools", "toolchain-manifest.json");

    public static readonly ResolvedHostExecutable Node =
        new(HostToolIds.Node, Path.Combine(Root, "node"), HostExecutableResolutionSource.Path);

    public static readonly ValidatedHostToolCompatibility NodeCompatibility = new(HostToolIds.Node, new(24, 0), []);

    public static PinnedToolchainManifest Manifest(params PinnedPlatformAssetDescriptor[] assets) => new()
    {
        SchemaVersion = "1",
        PackageId = Id,
        PackageVersion = Version,
        Assets = [.. assets],
    };

    public static ToolchainPackagePaths Paths() => new(
        Id,
        Version,
        ManifestPath,
        new(Id, Version, "command", "diagnostic", "compiler"),
        new(Id, Version, "1", "node", new(24, 0), "command", "module", "apache", "llvm", "mit", "readme"),
        new(Id, Version, "node", new(24, 0), "inspect", "binaryen", "wasm-opt", "wasm-merge", "wasm-ctor-eval", "132"),
        new(Id, Version, "1", "2", "node", new(24, 0), "entry", "lock", "integrity", "notices", "policy",
            new("root", "http", []), new("root", "sockets", [])),
        new(Id, Version, "1", "node", new(24, 0), "command", "entry", "lock", "integrity", "notices", "policy"),
        new(Id, Version, "zones", "2026c"));
}
