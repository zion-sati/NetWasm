// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.Environment;
using static NetWasm.Hosting.Build.Tests.ToolchainPackageFixtures;

namespace NetWasm.Hosting.Build.Tests;

public sealed class ToolchainPackageIdentityVerifierTests
{
    private readonly ToolchainPackageIdentityVerifier _verifier = new();

    [Fact]
    public void PartsOfTheManifestsPackageAreAccepted() => _verifier.Verify(Manifest(), Paths());

    public static TheoryData<string, string, string> OtherIdentities()
    {
        var data = new TheoryData<string, string, string>();
        foreach (var part in new[] { "wasm-tools", "raw", "jco", "bundle", "wit", "time zones" })
        {
            data.Add(part, "Other", ToolchainPackageFixtures.Version);
            data.Add(part, Id, "9.9.9");
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(OtherIdentities))]
    public void APartOfAnotherPackageOrVersionIsRejected(string part, string id, string version)
    {
        var paths = Paths();
        paths = part switch
        {
            "wasm-tools" => paths with { WasmTools = paths.WasmTools with { PackageId = id, PackageVersion = version } },
            "raw" => paths with { RawInspection = paths.RawInspection with { PackageId = id, PackageVersion = version } },
            "jco" => paths with { Jco = paths.Jco with { PackageId = id, PackageVersion = version } },
            "bundle" => paths with { HostingBundle = paths.HostingBundle with { PackageId = id, PackageVersion = version } },
            "wit" => paths with { WitPackages = paths.WitPackages with { PackageId = id, PackageVersion = version } },
            _ => paths with { TimeZones = paths.TimeZones with { PackageId = id, PackageVersion = version } },
        };

        var failure = Assert.Throws<InvalidDataException>(() => _verifier.Verify(Manifest(), paths));

        Assert.Equal(
            part == "time zones"
                ? "The Toolchain time zone source must belong to one Toolchain package identity."
                : "Resolved Toolchain assets do not share the manifest package identity.",
            failure.Message);
    }

    [Fact]
    public void TheManifestAndThePathsAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => _verifier.Verify(null!, Paths()));
        Assert.Throws<ArgumentNullException>(() => _verifier.Verify(Manifest(), null!));
    }
}
