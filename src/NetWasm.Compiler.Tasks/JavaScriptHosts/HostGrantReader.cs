// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.JavaScriptHosts;

internal sealed class HostGrantReader : IHostGrantReader
{
    private const string Wall = "wall";
    private const string Monotonic = "monotonic";

    public HostGrants Read(IEnumerable<string> clocks, bool randomness, string network)
    {
        ArgumentNullException.ThrowIfNull(clocks);
        var granted = clocks.ToHashSet(StringComparer.Ordinal);
        if (granted.FirstOrDefault(clock => clock is not (Wall or Monotonic)) is { } unknown)
        {
            throw new InvalidTaskInputException($"NetWasmClockGrant '{unknown}' must be wall or monotonic.");
        }
        return new(granted.Contains(Wall), granted.Contains(Monotonic), randomness, network switch
        {
            "allowAll" => true,
            "denyAll" => false,
            _ => throw new InvalidTaskInputException($"NetWasmNetworkPolicy '{network}' must be allowAll or denyAll."),
        });
    }
}
