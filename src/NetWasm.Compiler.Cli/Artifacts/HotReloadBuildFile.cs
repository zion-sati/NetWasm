// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.Artifacts;

/// <summary>What the file beside a hot-reload build's core module says, as JSON.</summary>
/// <param name="Program">The program's name.</param>
/// <param name="Build">The build's ID.</param>
/// <param name="Module">The ID of the build whose module is there. Another one than this build's is its load patch's base.</param>
/// <param name="From">The ID of the build that the patch applies to, or null without a patch.</param>
/// <param name="Restart">Why a program running the build before has to start again, where the compiler knows.</param>
internal sealed record HotReloadBuildFile(string Program, string Build, string Module, string? From, string? Restart)
{
    public const string Suffix = ".hot-reload.json";
}
