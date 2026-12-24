// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>What several WASI functions of a program share.</summary>
public static class HostWasiStates
{
    /// <summary>What the program waits with: its waitable sets and its subtasks.</summary>
    public static HostWasiState Waits { get; } = new("waits", new("createWaits(host, canonical)", [new("host-waits.mjs", "createWaits")]));

    /// <summary>What the calls of HTTP requests share: the fields, requests and responses the program holds.</summary>
    public static HostWasiState Http { get; } =
        new("http", new("createHttp(host, canonical, waits)", [new("host-http.mjs", "createHttp")])) { Needs = Waits };
}
