// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Rewriting;

namespace NetWasm.FastEdits.Edits;

/// <summary>Where the edits since a build are.</summary>
/// <param name="Inputs">All that the build read besides C# sources, as it was then.</param>
/// <param name="Built">The build's assembly.</param>
/// <param name="Last">That of the newest build or run of Avalonia's task.</param>
/// <param name="XamlTask">How the build made that of the C# compiler's output. Null for a project without Avalonia.</param>
/// <param name="Sources">The sources of the last edit that was looked at, whether the page has it or not.</param>
/// <param name="Shown">The C# compiler's output that the page runs.</param>
internal sealed record SessionState(
    EditBuild Build,
    ImmutableDictionary<string, FileState> Inputs,
    EmittedAssembly Built,
    RewrittenAssembly Last,
    XamlTask? XamlTask,
    ProjectSources Sources,
    EmittedAssembly Shown)
{
    /// <summary>A C# file is there that no build knew, and nobody has asked yet whether the project takes it.</summary>
    public bool HasOtherFiles { get; init; }
}
