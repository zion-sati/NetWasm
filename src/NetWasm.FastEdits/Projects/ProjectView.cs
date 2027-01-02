// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Projects;

/// <summary>What only an evaluation of the project tells about it.</summary>
/// <param name="Files">The project's file and all that it imports.</param>
/// <param name="Folders">Where a new C# file can belong to the project, with everything below them.</param>
/// <param name="Compiled">The C# files that the project names. A target can add others.</param>
/// <param name="Obstacle">Why an edit could show something else than a build. Null if nothing is known.</param>
/// <param name="Conditions">What the project's conditions look for, and whether a new C# file can change the project in another way (<see cref="ConditionFiles.AreAll"/>).</param>
internal sealed record ProjectView(ImmutableArray<string> Files, ImmutableArray<string> Folders, ImmutableArray<string> Compiled, string? Obstacle, ConditionFiles Conditions, ImmutableArray<string> Missing);
