// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading;
using System.Threading.Tasks;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Edits;

internal interface IEditStarter
{
    Task<StartedEdit> StartAsync(ProjectSources sources, CancellationToken cancellationToken);
}
