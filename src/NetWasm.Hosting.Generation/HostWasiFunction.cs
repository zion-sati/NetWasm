// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>What several WASI functions of a program share, such as its open files, kept in a variable of the table.</summary>
public sealed record HostWasiState(string Variable, HostExpression Creation)
{
    /// <summary>The state this one is created from, or null.</summary>
    public HostWasiState? Needs { get; init; }

    /// <summary>How many states come before this one.</summary>
    public int Depth => Needs is null ? 0 : Needs.Depth + 1;
}

/// <summary>A WASI function a generated host serves, and the state it works on, or null for none.</summary>
public sealed record HostWasiFunction(HostExpression Code, HostWasiState? State);
