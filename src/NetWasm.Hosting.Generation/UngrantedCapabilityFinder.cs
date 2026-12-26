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
            .Select(name => Denial(name, request.Grants) is { } denial ? $"it uses {name}, and {denial}" : null)
            .FirstOrDefault(static denial => denial is not null);
    }

    // How the project denies the interface and what grants it, or null for one it grants.
    private static string? Denial(string name, HostGrants grants) => name switch
    {
        "wasi:clocks/system-clock" => grants.WallClock ? null : MissingClock("wall"),
        "wasi:clocks/monotonic-clock" => grants.MonotonicClock ? null : MissingClock("monotonic"),
        _ when name.StartsWith(RandomPackage, StringComparison.Ordinal) =>
            grants.Randomness ? null : "NetWasmRandomness is false. Remove the property to grant random numbers",
        _ when name.StartsWith(HttpPackage, StringComparison.Ordinal) =>
            grants.Network ? null : "NetWasmNetworkPolicy is denyAll. Remove the property to grant the network",
        _ => null,
    };

    private static string MissingClock(string clock) =>
        $"no NetWasmClockGrant item grants it. Add <NetWasmClockGrant Include=\"{clock}\" /> to the project";
}
