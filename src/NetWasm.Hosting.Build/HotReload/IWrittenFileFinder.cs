// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

internal interface IWrittenFileFinder
{
    // Those of the files, given by their full paths, that people write and not a build. The first project is the one that is built.
    IReadOnlyList<string> Find(IReadOnlyList<string> files, IReadOnlyList<ProjectFolders> projects);
}
