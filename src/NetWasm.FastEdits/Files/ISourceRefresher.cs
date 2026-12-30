// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Threading;

namespace NetWasm.FastEdits.Files;

internal interface ISourceRefresher
{
    // What is on disk now. The project is the same object if all texts are the same. Throws OtherSourcesException if a file is gone for good, or back.
    ProjectSources Refresh(ProjectSources sources, CancellationToken cancellationToken);
}
