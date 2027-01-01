// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.JavaScriptHosts;

/// <summary>What a program's JavaScript host is written from, and where to.</summary>
internal sealed record HostProgramRequest(
    string InteropManifestPath,
    string Target,
    string ModulePath,
    string HelperFolder,
    string OutputPath,
    HostGrants Grants)
{
    public ImmutableArray<ServedWasiInterface> ServedInterfaces { get; init; } = [];

    /// <summary>Whether the host runs the program's Main, rather than give JavaScript its exports.</summary>
    public bool IsCommand { get; init; }

    /// <summary>Whether the build lets the program use relaxed SIMD.</summary>
    public bool RelaxedSimd { get; init; }

    /// <summary>Whether the program's collector never collects.</summary>
    public bool NeverCollects { get; init; }

    /// <summary>Whether the host takes the program's WASI imports from its raw adapter.</summary>
    public bool UsesAdapter { get; init; }
}
