// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.TimeZoneInfoFacadeQualification;

internal sealed class TimeZoneInfoFacadeAssetConfiguration : IDisposable
{
    private TimeZoneInfoFacadeAssetConfiguration(
        string? assetPath,
        string timeZone,
        string? temporaryAssetPath)
    {
        AssetPath = assetPath;
        TimeZone = timeZone;
        TemporaryAssetPath = temporaryAssetPath;
    }

    internal string? AssetPath { get; }

    internal string TimeZone { get; }

    private string? TemporaryAssetPath { get; }

    // The selected asset, run in TZ's zone (Australia/Melbourne when TZ is unset) or the given one.
    internal static TimeZoneInfoFacadeAssetConfiguration FromEnvironment(string? timeZone = null)
    {
        var assetPath = Environment.GetEnvironmentVariable(
            "NETWASM_TIMEZONE_ASSET_PATH");
        if (string.IsNullOrWhiteSpace(assetPath) || !File.Exists(assetPath))
        {
            throw new InvalidOperationException(
                "NETWASM_TIMEZONE_ASSET_PATH must name the selected timezone asset.");
        }

        return new(
            Path.GetFullPath(assetPath),
            timeZone ?? (Environment.GetEnvironmentVariable("TZ") is { Length: > 0 } configured
                ? configured
                : "Australia/Melbourne"),
            null);
    }

    internal static TimeZoneInfoFacadeAssetConfiguration Missing(
        string timeZone) => new(null, timeZone, null);

    internal static TimeZoneInfoFacadeAssetConfiguration Corrupt(
        string sourceAssetPath,
        string directory,
        string timeZone)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceAssetPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentException.ThrowIfNullOrWhiteSpace(timeZone);
        if (!File.Exists(sourceAssetPath))
        {
            throw new InvalidOperationException(
                "NETWASM_TIMEZONE_ASSET_PATH must name the selected timezone asset.");
        }

        var corruptPath = Path.Combine(directory, "timezone-corrupt.nwtz");
        var contents = File.ReadAllBytes(sourceAssetPath);
        if (contents.Length == 0)
        {
            throw new InvalidOperationException("timezone asset is empty");
        }

        // Hosts verify the digest before mounting, so the guest only rejects data it cannot read.
        contents[0] ^= 0x01;
        File.WriteAllBytes(corruptPath, contents);
        return new(corruptPath, timeZone, corruptPath);
    }

    public void Dispose()
    {
        if (TemporaryAssetPath is not null && File.Exists(TemporaryAssetPath))
        {
            File.Delete(TemporaryAssetPath);
        }
    }
}
