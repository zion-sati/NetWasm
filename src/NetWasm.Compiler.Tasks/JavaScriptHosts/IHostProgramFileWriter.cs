// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.JavaScriptHosts;

/// <summary>What was written: what a generated host does not serve, or null, and whether the program uses files.</summary>
internal sealed record HostProgramResult(string? Unsupported, bool MountsFiles)
{
    /// <summary>Whether the program may read its own symbols files, such as its type names.</summary>
    public bool ReadsSymbols { get; init; }
}

internal interface IHostProgramFileWriter
{
    /// <summary>
    /// Writes the program's own part of its JavaScript host, or nothing when a generated host does not serve something the
    /// program uses.
    /// </summary>
    HostProgramResult Write(HostProgramRequest request);
}
