// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using NetWasm.FastEdits.Projects;

namespace NetWasm.FastEdits.Files;

internal interface ISourceFinder
{
    // With the C# files that the project has now. The same sources if it has no others.
    Task<FoundSources> FindAsync(ProjectEvaluation? project, ProjectSources sources, ImmutableDictionary<string, FileState> inputs, CancellationToken cancellationToken);
}
