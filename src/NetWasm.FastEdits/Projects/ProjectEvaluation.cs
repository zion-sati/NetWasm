// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.FastEdits.Projects;

/// <summary>How to ask MSBuild once more what belongs to the project, as the last build saw it.</summary>
/// <param name="DotNet">The .NET host.</param>
/// <param name="BuildFolder">Where MSBuild is.</param>
/// <param name="Properties">Those that the build was given.</param>
/// <param name="OwnFolder">The project's obj, where targets write the sources that the project does not name.</param>
/// <param name="Found">The C# files and folders that a condition of the project looks for and found, but for what is in <paramref name="OwnFolder"/>.</param>
internal sealed record ProjectEvaluation(string DotNet, string BuildFolder, string Project, ImmutableDictionary<string, string> Properties, string OwnFolder, ImmutableArray<string> Found);
