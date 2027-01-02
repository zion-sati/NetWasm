// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.FastEdits.Environments;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Rewriting;

namespace NetWasm.FastEdits.Sessions;

/// <summary>What the last build left for the edits after it.</summary>
/// <param name="Identity">What tells the build from others, by the mark that it left.</param>
/// <param name="CompilerFolder">Where the C# compiler of the build is. This process runs with it.</param>
/// <param name="BuildFolder">Where MSBuild is. Avalonia's task gets its libraries from there.</param>
/// <param name="CompilerArguments">Those that the build gave the C# compiler.</param>
/// <param name="ProjectFolder">Where the C# compiler ran.</param>
/// <param name="CompilerOutput">The SHA-256 of the C# compiler's assembly, from before any later step of the build.</param>
/// <param name="CompileStarted">A source that was saved later may be missing in the build.</param>
/// <param name="Assembly">The assembly that the build gave nwc, with its symbols beside it.</param>
/// <param name="XamlTask">How the build made that of the C# compiler's output. Null for a project without Avalonia.</param>
/// <param name="Variables">Those that change what nwc does.</param>
/// <param name="Folders">Where a new C# file can belong to the project, with everything below them.</param>
/// <param name="OwnFolder">The project's obj. The development server makes no folder outside it.</param>
/// <param name="Inputs">All that the build read besides C# sources, as it was before that.</param>
/// <param name="Code">All that this process may load, as it was then: the C# compiler, MSBuild, generators, analyzers and Avalonia's task.</param>
internal sealed record SessionNote(
    string Identity,
    EditBuild Build,
    string CompilerFolder,
    string BuildFolder,
    ImmutableArray<string> CompilerArguments,
    string ProjectFolder,
    string CompilerOutput,
    DateTime CompileStarted,
    string Assembly,
    XamlTask? XamlTask,
    EnvironmentNote Variables,
    ImmutableArray<string> Folders,
    string OwnFolder,
    ImmutableDictionary<string, FileState> Inputs,
    ImmutableDictionary<string, FileState> Code)
{
    /// <summary>Tells this program from any other version of it, wherever it is.</summary>
    public static Guid ThisProgram { get; } = typeof(SessionNote).Module.ModuleVersionId;

    /// <summary>The program that wrote the note. Another one may give a value another meaning, or not have it.</summary>
    public Guid? Program { get; init; }
}
