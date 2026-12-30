// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.FastEdits.Projects;

internal interface ISearchedFileFinder
{
    // What MSBuild, NuGet and the .NET host look for from the folder of the project's file on.
    SearchedFiles FindForProject(string project);

    // What the C# compiler is given for these files.
    SearchedFiles FindForSources(IEnumerable<string> sources);
}
