// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Nwc;
using NetWasm.FastEdits.Placing;
using NetWasm.FastEdits.Projects;

namespace NetWasm.FastEdits.HandOvers;

/// <summary>What an edit needs of the last build to be compiled and placed.</summary>
/// <param name="Folder">The folder of the project's edits, which the build made. No other process of the user's builds in it.</param>
/// <param name="Note">The file in which the build left all this, as it was read. Each build deletes it before anything else.</param>
/// <param name="AssemblyName">The name of the program's assembly without its extension.</param>
internal sealed record EditBuild(string Folder, ImmutableDictionary<string, FileState> Note, string AssemblyName, NwcCommand Nwc, EditSite Site)
{
    /// <summary>For a C# file that no build knew. Null if such a file needs a build.</summary>
    public ProjectEvaluation? Evaluation { get; init; }
}
