// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading;
using System.Threading.Tasks;

namespace NetWasm.FastEdits.Projects;

internal interface IProjectItemReader
{
    // As the project's folder is now.
    Task<ProjectItems> ReadAsync(ProjectEvaluation project, CancellationToken cancellationToken);
}
