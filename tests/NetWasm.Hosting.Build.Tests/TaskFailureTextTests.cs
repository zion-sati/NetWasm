// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.MsBuild;
using NetWasm.TimeZones;
using NetWasm.Toolchain.Prerequisites;
using NetWasm.Toolchain.Resolution;

namespace NetWasm.Hosting.Build.Tests;

public sealed class TaskFailureTextTests
{
    public static TheoryData<Exception> DeliberateFailures() =>
    [
        new InvalidTaskInputException("deliberate"),
        new TimeZoneSelectionException("deliberate"),
        new HostExecutableResolutionException(
            HostToolIds.Node, HostExecutableResolutionFailure.ConfiguredExecutableNotFound, "deliberate"),
        new HostToolCompatibilityException(
            HostToolIds.WasmTools, HostToolCompatibilityFailure.VersionMismatch, "deliberate"),
        new HostToolsPackageException("deliberate"),
    ];

    [Theory]
    [MemberData(nameof(DeliberateFailures))]
    public void ADeliberateFailureIsItsMessage(Exception exception) =>
        Assert.Equal("deliberate", TaskFailureText.Describe(exception));

    [Fact]
    public void AMissingOrUndeclaredToolchainAssetIsItsMessage()
    {
        Assert.Equal(
            "Pinned NetWasm toolchain asset is missing: '/missing'.",
            TaskFailureText.Describe(new ToolchainAssetMissingException("/missing")));
        Assert.Equal(
            "The Toolchain package does not declare platform asset 'asset'.",
            TaskFailureText.Describe(new UnsupportedPlatformAssetException("asset")));
    }

    [Fact]
    public void ADeliberateFailureKeepsTheExceptionThatCausedIt()
    {
        var cause = Thrown(new IOException("disk failed"));

        var text = TaskFailureText.Describe(new HostToolsPackageException("The package file is unavailable.", cause));

        Assert.StartsWith(
            "The package file is unavailable. System.IO.IOException: disk failed",
            text,
            StringComparison.Ordinal);
        Assert.Contains("   at ", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnexpectedExceptionIsCarriedWhole()
    {
        var text = TaskFailureText.Describe(Thrown(new InvalidOperationException("defect")));

        Assert.StartsWith("System.InvalidOperationException: defect", text, StringComparison.Ordinal);
        Assert.Contains("   at ", text, StringComparison.Ordinal);
    }

    private static Exception Thrown(Exception exception)
    {
        try
        {
            throw exception;
        }
        catch (Exception caught)
        {
            return caught;
        }
    }
}
