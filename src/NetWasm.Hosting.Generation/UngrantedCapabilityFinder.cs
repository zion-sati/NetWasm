// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Finds an import of a clock, a random source or the network that the project does not grant.</summary>
public sealed class UngrantedCapabilityFinder : IUnsupportedHostFeatureFinder
{
    private const string RandomPackage = "wasi:random/";
    private const string HttpPackage = "wasi:http/";

    public string? Find(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Imports.Select(import => import.WasiInterface).OfType<string>()
            .Select(name => Denying(name, request.Grants) is { } setting
                ? $"{setting} does not grant {name}, which the program imports"
                : null)
            .FirstOrDefault(static denial => denial is not null);
    }

    // The project's setting that denies the interface, or null for one it grants.
    private static string? Denying(string name, HostGrants grants) => name switch
    {
        "wasi:clocks/system-clock" => grants.WallClock ? null : "NetWasmClockGrant",
        "wasi:clocks/monotonic-clock" => grants.MonotonicClock ? null : "NetWasmClockGrant",
        _ when name.StartsWith(RandomPackage, StringComparison.Ordinal) => grants.Randomness ? null : "NetWasmRandomness",
        _ when name.StartsWith(HttpPackage, StringComparison.Ordinal) => grants.Network ? null : "NetWasmNetworkPolicy",
        _ => null,
    };
}
