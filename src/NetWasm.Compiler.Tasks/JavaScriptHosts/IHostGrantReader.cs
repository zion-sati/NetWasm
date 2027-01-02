// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.JavaScriptHosts;

internal interface IHostGrantReader
{
    /// <summary>Reads what a project grants its program, and rejects a clock or network policy that does not exist.</summary>
    HostGrants Read(IEnumerable<string> clocks, bool randomness, string network);
}
